using System.ClientModel;
using System.Globalization;
using System.Text.Json;
using Azure.AI.OpenAI;
using Azure.Identity;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SplitGuru.Application.DTOs;
using SplitGuru.Application.Interfaces;
using SplitGuru.Application.Services;
using SplitGuru.Domain.Enums;
using SplitGuru.Domain.Exceptions;
using SplitGuru.Infrastructure.Configuration;

namespace SplitGuru.Infrastructure.AI;

public sealed class AzureFoundryExpenseAgentService : IAiExpenseAssistantService
{
    private const string DefaultModelName = "gpt-4.1-mini";
    private const string ProviderLabel = "Azure AI Foundry (Microsoft Agent Framework)";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly IOptionsMonitor<AzureFoundryOptions> _optionsMonitor;
    private readonly IUserRepository _users;
    private readonly GroupService _groups;
    private readonly FriendService _friends;
    private readonly ILoggerFactory _loggerFactory;
    private readonly ILogger<AzureFoundryExpenseAgentService> _logger;

    public AzureFoundryExpenseAgentService(
        IOptionsMonitor<AzureFoundryOptions> optionsMonitor,
        IUserRepository users,
        GroupService groups,
        FriendService friends,
        ILoggerFactory loggerFactory,
        ILogger<AzureFoundryExpenseAgentService> logger)
    {
        _optionsMonitor = optionsMonitor;
        _users = users;
        _groups = groups;
        _friends = friends;
        _loggerFactory = loggerFactory;
        _logger = logger;
    }

    public AiStatusDto GetStatus()
    {
        var resolved = ResolveConfiguration();
        return new AiStatusDto(
            Configured: resolved.IsConfigured,
            Model: resolved.DeploymentName,
            Provider: ProviderLabel,
            Message: resolved.StatusMessage);
    }

    public async Task<ParsedExpenseDraftDto> ParseExpenseAsync(
        string actorUserId,
        ParseAiExpenseRequest request,
        CancellationToken ct = default)
    {
        var rawInput = request.Input?.Trim() ?? string.Empty;
        if (rawInput.Length < 2)
        {
            throw new ValidationDomainException("ai_input_empty", "Please speak or enter an expense description to parse.");
        }

        var config = ResolveConfiguration();
        if (!config.IsConfigured || config.EndpointUri is null)
        {
            throw new ValidationDomainException(
                "ai_not_configured",
                config.StatusMessage ?? "Azure AI Foundry is not configured yet.");
        }

        var user = await _users.GetByIdAsync(actorUserId, ct)
            ?? throw new NotFoundDomainException("user_not_found", "Current user not found.");

        var groupSummaries = await _groups.ListUserGroupsAsync(actorUserId, includeArchived: false, ct);
        var groupDetails = new List<GroupDetailDto>();
        foreach (var g in groupSummaries.Take(25))
        {
            var detail = await _groups.GetGroupDetailAsync(actorUserId, g.Id, ct);
            groupDetails.Add(detail);
        }

        var friends = await _friends.ListFriendsAsync(actorUserId, ct);

        var todayLocal = ResolveTodayDate(user.Timezone);
        var contextJson = BuildContextJson(user, groupDetails, friends, request.DefaultGroupId, todayLocal);

        var systemPrompt = BuildSystemPrompt();
        var userPrompt = $$"""
            Mode: {{(string.Equals(request.InputMode, "voice", StringComparison.OrdinalIgnoreCase) ? "voice_transcript" : "text_input")}}
            User input:
            "{{rawInput}}"

            User & SplitGuru workspace context (JSON):
            {{contextJson}}
            """;

        AzureOpenAIClient azureClient = !string.IsNullOrWhiteSpace(config.ApiKey)
            ? new AzureOpenAIClient(config.EndpointUri, new ApiKeyCredential(config.ApiKey))
            : new AzureOpenAIClient(config.EndpointUri, new DefaultAzureCredential());

        IChatClient chatClient = azureClient
            .GetChatClient(config.DeploymentName)
            .AsIChatClient();

        ChatClientAgent agent = new(
            chatClient,
            new ChatClientAgentOptions
            {
                Name = "SplitGuruExpenseAgent",
                Description = "Parses natural-language voice transcripts and text into structured SplitGuru expenses.",
                ChatOptions = new ChatOptions
                {
                    Instructions = systemPrompt,
                    Temperature = 0.1f,
                    ResponseFormat = ChatResponseFormat.Json
                }
            },
            loggerFactory: _loggerFactory);

        AgentResponse agentResponse;
        try
        {
            agentResponse = await agent.RunAsync(userPrompt, cancellationToken: ct);
        }
        catch (ClientResultException ex)
        {
            _logger.LogWarning(ex, "Azure AI Foundry call failed with status {Status}", ex.Status);
            throw new ValidationDomainException(
                "ai_provider_error",
                $"Azure AI Foundry request failed (HTTP {ex.Status}). Verify endpoint, API key, and deployment '{config.DeploymentName}'.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Azure AI Foundry expense agent failed");
            throw new ValidationDomainException(
                "ai_invocation_failed",
                "Could not parse the expense with Azure AI Foundry right now. Please check credentials and connectivity.");
        }

        var rawJson = StripCodeFences(agentResponse.Text);
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            throw new ValidationDomainException("ai_empty_response", "The AI agent returned an empty response. Please rephrase your expense.");
        }

        AgentExpensePayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<AgentExpensePayload>(rawJson, JsonOptions);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Invalid JSON from AI agent: {RawJson}", rawJson);
            throw new ValidationDomainException("ai_invalid_json", "The AI agent output could not be read cleanly. Please try again.");
        }

        if (payload is null)
        {
            throw new ValidationDomainException("ai_invalid_json", "The AI agent output was empty. Please try again.");
        }

        return NormalizeDraft(
            payload,
            rawInput,
            user.Id,
            user.DisplayName,
            user.PreferredCurrency,
            todayLocal,
            request.DefaultGroupId,
            groupDetails,
            friends);
    }

    private ResolvedFoundryConfig ResolveConfiguration()
    {
        var opts = _optionsMonitor.CurrentValue;

        var rawEndpoint = FirstNonEmpty(
            opts.Endpoint,
            Environment.GetEnvironmentVariable("AZURE_FOUNDRY_ENDPOINT"),
            Environment.GetEnvironmentVariable("AZURE_OPENAI_ENDPOINT"));

        var apiKey = FirstNonEmpty(
            opts.ApiKey,
            Environment.GetEnvironmentVariable("AZURE_FOUNDRY_API_KEY"),
            Environment.GetEnvironmentVariable("AZURE_OPENAI_API_KEY"));

        var deploymentEnv = FirstNonEmpty(
            Environment.GetEnvironmentVariable("AZURE_FOUNDRY_DEPLOYMENT"),
            Environment.GetEnvironmentVariable("AZURE_FOUNDRY_MODEL"),
            Environment.GetEnvironmentVariable("AZURE_OPENAI_DEPLOYMENT"));

        var deploymentName = !string.IsNullOrWhiteSpace(opts.DeploymentName) &&
                             !string.Equals(opts.DeploymentName, DefaultModelName, StringComparison.OrdinalIgnoreCase)
            ? opts.DeploymentName.Trim()
            : deploymentEnv ?? (string.IsNullOrWhiteSpace(opts.DeploymentName) ? DefaultModelName : opts.DeploymentName.Trim());

        var useManagedIdentity = opts.UseManagedIdentity ||
            string.Equals(Environment.GetEnvironmentVariable("AZURE_FOUNDRY_USE_MANAGED_IDENTITY"), "true", StringComparison.OrdinalIgnoreCase);

        if (string.IsNullOrWhiteSpace(rawEndpoint))
        {
            return new ResolvedFoundryConfig(
                IsConfigured: false,
                EndpointUri: null,
                ApiKey: apiKey,
                DeploymentName: deploymentName,
                UseManagedIdentity: useManagedIdentity,
                StatusMessage: "Set AZURE_FOUNDRY_ENDPOINT and AZURE_FOUNDRY_API_KEY (or AzureFoundry__Endpoint and AzureFoundry__ApiKey) to enable AI expense parsing.");
        }

        if (!Uri.TryCreate(rawEndpoint.Trim(), UriKind.Absolute, out var parsedUri) ||
            (parsedUri.Scheme != Uri.UriSchemeHttps && parsedUri.Scheme != Uri.UriSchemeHttp))
        {
            return new ResolvedFoundryConfig(
                IsConfigured: false,
                EndpointUri: null,
                ApiKey: apiKey,
                DeploymentName: deploymentName,
                UseManagedIdentity: useManagedIdentity,
                StatusMessage: "AZURE_FOUNDRY_ENDPOINT must be a valid https:// URL.");
        }

        if (string.IsNullOrWhiteSpace(apiKey) && !useManagedIdentity)
        {
            return new ResolvedFoundryConfig(
                IsConfigured: false,
                EndpointUri: null,
                ApiKey: null,
                DeploymentName: deploymentName,
                UseManagedIdentity: false,
                StatusMessage: "Set AZURE_FOUNDRY_API_KEY (or set AZURE_FOUNDRY_USE_MANAGED_IDENTITY=true) to authenticate with Azure AI Foundry.");
        }

        // Normalize Foundry project URLs (e.g. https://<resource>.services.ai.azure.com/api/projects/<project>) to base resource origin
        var baseEndpoint = new Uri($"{parsedUri.Scheme}://{parsedUri.Authority}");

        return new ResolvedFoundryConfig(
            IsConfigured: true,
            EndpointUri: baseEndpoint,
            ApiKey: apiKey,
            DeploymentName: deploymentName,
            UseManagedIdentity: useManagedIdentity,
            StatusMessage: null);
    }

    private static string ResolveTodayDate(string? timezoneId)
    {
        if (!string.IsNullOrWhiteSpace(timezoneId))
        {
            try
            {
                var tz = TimeZoneInfo.FindSystemTimeZoneById(timezoneId);
                return TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, tz).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            }
            catch (TimeZoneNotFoundException)
            {
            }
            catch (InvalidTimeZoneException)
            {
            }
        }

        return DateTimeOffset.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    private static string BuildContextJson(
        SplitGuru.Domain.Entities.User user,
        List<GroupDetailDto> groups,
        IReadOnlyList<FriendDto> friends,
        string? defaultGroupId,
        string todayDate)
    {
        var context = new
        {
            todayDate,
            defaultGroupId,
            currentUser = new
            {
                userId = user.Id,
                displayName = user.DisplayName,
                preferredCurrency = user.PreferredCurrency
            },
            groups = groups.Select(g => new
            {
                groupId = g.Id,
                name = g.Name,
                defaultCurrency = g.DefaultCurrency,
                members = g.Members
                    .Where(m => m.Status == GroupMemberStatus.Active)
                    .Select(m => new { userId = m.UserId, displayName = m.DisplayName, email = m.Email })
                    .ToList()
            }).ToList(),
            friends = friends.Select(f => new
            {
                userId = f.UserId,
                displayName = f.DisplayName,
                email = f.Email
            }).ToList()
        };

        return JsonSerializer.Serialize(context);
    }

    private static string BuildSystemPrompt()
    {
        return """
            You are SplitGuru's intelligent expense-entry agent.
            Your job is to convert a user's spoken transcript or typed text into a single JSON object matching the exact schema below.

            Rules:
            1. Output ONLY valid JSON (no markdown fences, no commentary outside JSON).
            2. Match `groupId`, payer `userId`, and split `userId` strictly from the provided `groups`, `members`, `friends`, and `currentUser` IDs. Never invent IDs.
            3. Resolve words like "me", "I", "myself" to `currentUser.userId`.
            4. If the user names a friend or group member with a slight spelling/voice transcription variation (e.g., phonetic match), match the closest person from the workspace context and mention it in `warnings` if ambiguous.
            5. If the user names people who do not appear anywhere in `groups` or `friends`, do NOT invent a userId; instead omit them and add a clear warning in `warnings`.
            6. If `defaultGroupId` is provided and no other group is specified, prefer `defaultGroupId` unless the expense clearly refers to specific non-group friends. If a group name is mentioned, match its `groupId` and include the relevant group members in `splits` (all active members if "everyone" or no specific subset is stated).
            7. All amounts in JSON must be in MAJOR currency units (e.g., 1250.50 for ₹1250.50 or $1250.50).
               - If "split equally" or split method isn't specified, use `"splitMethod": "Equal"`.
               - If exact amounts per person are stated (e.g., "Rahul 400 and me 600"), use `"splitMethod": "Exact"` and set `exactAmountMajor` on each split entry.
               - If percentages are stated (e.g., "70% me, 30% Priya"), use `"splitMethod": "Percentage"` and set `percentage` (must total 100).
               - If shares/ratios are stated (e.g., "2:1" or "2 shares me, 1 share Alex"), use `"splitMethod": "Ratio"` and set `ratio`.
            8. If no payer is mentioned, assume `currentUser.userId` paid `amountMajor`.
            9. Use ISO date `YYYY-MM-DD` relative to `todayDate` (default to `todayDate` if omitted).
            10. Pick the single best `category` from: Food, Groceries, Rent, Utilities, Travel, Transport, Hotel, Shopping, Entertainment, Healthcare, Education, Other.
            11. Currency: 3-letter uppercase ISO code (`INR`, `USD`, `EUR`, `GBP`, etc.). Detect currency words/symbols like ₹/rupees/rs -> INR, $/dollars -> USD, €/euros -> EUR, £/pounds -> GBP; otherwise use the matched group's `defaultCurrency` or `currentUser.preferredCurrency`.

            Output JSON schema:
            {
              "groupId": "string or null",
              "description": "short concise title (2-80 chars)",
              "amountMajor": 0.0,
              "currency": "INR",
              "expenseDate": "YYYY-MM-DD",
              "category": "Food",
              "notes": "optional string or null",
              "splitMethod": "Equal",
              "payers": [
                { "userId": "string", "amountMajor": 0.0 }
              ],
              "splits": [
                { "userId": "string", "exactAmountMajor": null, "percentage": null, "ratio": null }
              ],
              "confidence": 0.92,
              "assistantSummary": "One concise friendly sentence explaining the parsed expense.",
              "warnings": ["optional warning strings"]
            }
            """;
    }

    private static ParsedExpenseDraftDto NormalizeDraft(
        AgentExpensePayload payload,
        string rawInput,
        string actorUserId,
        string actorDisplayName,
        string actorPreferredCurrency,
        string todayDate,
        string? defaultGroupId,
        List<GroupDetailDto> groups,
        IReadOnlyList<FriendDto> friends)
    {
        var warnings = payload.Warnings?
            .Where(w => !string.IsNullOrWhiteSpace(w))
            .Select(w => w.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList() ?? [];

        var participantNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [actorUserId] = actorDisplayName
        };

        foreach (var f in friends)
        {
            participantNames.TryAdd(f.UserId, f.DisplayName);
        }

        foreach (var g in groups)
        {
            foreach (var m in g.Members.Where(m => m.Status == GroupMemberStatus.Active))
            {
                participantNames.TryAdd(m.UserId, m.DisplayName);
            }
        }

        var groupMap = groups.ToDictionary(g => g.Id, g => g, StringComparer.OrdinalIgnoreCase);
        GroupDetailDto? matchedGroup = null;
        if (!string.IsNullOrWhiteSpace(payload.GroupId) && groupMap.TryGetValue(payload.GroupId.Trim(), out var foundGroup))
        {
            matchedGroup = foundGroup;
        }
        else if (!string.IsNullOrWhiteSpace(defaultGroupId) && groupMap.TryGetValue(defaultGroupId.Trim(), out var fallbackGroup))
        {
            matchedGroup = fallbackGroup;
        }

        var description = string.IsNullOrWhiteSpace(payload.Description)
            ? Truncate(rawInput, 80)
            : Truncate(payload.Description.Trim(), 200);

        var totalMinor = payload.AmountMajor > 0
            ? Math.Max(1L, (long)Math.Round(payload.AmountMajor * 100m, MidpointRounding.AwayFromZero))
            : 0L;

        if (totalMinor == 0)
        {
            warnings.Add("No expense amount was detected. Please enter the total amount before saving.");
        }

        var currency = !string.IsNullOrWhiteSpace(payload.Currency)
            ? payload.Currency.Trim().ToUpperInvariant()
            : (matchedGroup?.DefaultCurrency ?? actorPreferredCurrency);

        if (currency.Length > 10)
        {
            currency = actorPreferredCurrency;
        }

        var expenseDate = DateOnly.TryParseExact(payload.ExpenseDate?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate)
            ? parsedDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : todayDate;

        var category = Enum.TryParse<ExpenseCategory>(payload.Category?.Trim(), ignoreCase: true, out var parsedCategory)
            ? parsedCategory
            : ExpenseCategory.Other;

        var splitMethod = Enum.TryParse<SplitMethod>(payload.SplitMethod?.Trim(), ignoreCase: true, out var parsedMethod)
            ? parsedMethod
            : SplitMethod.Equal;

        // Normalize payers
        var payers = new List<ExpensePayerInputDto>();
        if (payload.Payers is not null)
        {
            foreach (var p in payload.Payers)
            {
                if (string.IsNullOrWhiteSpace(p.UserId) || !participantNames.ContainsKey(p.UserId))
                {
                    continue;
                }

                var amtMinor = p.AmountMajor > 0
                    ? (long)Math.Round(p.AmountMajor * 100m, MidpointRounding.AwayFromZero)
                    : 0L;

                if (amtMinor > 0 || totalMinor == 0)
                {
                    payers.Add(new ExpensePayerInputDto(p.UserId, Math.Max(0, amtMinor)));
                }
            }
        }

        payers = payers
            .GroupBy(p => p.UserId, StringComparer.OrdinalIgnoreCase)
            .Select(g => new ExpensePayerInputDto(g.Key, g.Sum(x => x.AmountMinor)))
            .ToList();

        if (payers.Count == 0)
        {
            payers.Add(new ExpensePayerInputDto(actorUserId, totalMinor));
        }
        else if (totalMinor > 0)
        {
            var payerSum = payers.Sum(p => p.AmountMinor);
            if (payerSum != totalMinor)
            {
                if (payers.Count == 1)
                {
                    payers[0] = payers[0] with { AmountMinor = totalMinor };
                }
                else
                {
                    var diff = totalMinor - payerSum;
                    payers[0] = payers[0] with { AmountMinor = Math.Max(1L, payers[0].AmountMinor + diff) };
                    warnings.Add("Adjusted payer amounts slightly so they sum to the total expense.");
                }
            }
        }

        // Normalize splits
        var splits = new List<ExpenseSplitInputDto>();
        var seenSplitUsers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (payload.Splits is not null)
        {
            foreach (var s in payload.Splits)
            {
                if (string.IsNullOrWhiteSpace(s.UserId) ||
                    !participantNames.ContainsKey(s.UserId) ||
                    !seenSplitUsers.Add(s.UserId))
                {
                    continue;
                }

                long? exactMinor = s.ExactAmountMajor.HasValue
                    ? Math.Max(0L, (long)Math.Round(s.ExactAmountMajor.Value * 100m, MidpointRounding.AwayFromZero))
                    : null;

                splits.Add(new ExpenseSplitInputDto(
                    UserId: s.UserId,
                    ExactAmountMinor: splitMethod == SplitMethod.Exact ? exactMinor : null,
                    Percentage: splitMethod == SplitMethod.Percentage ? s.Percentage : null,
                    Ratio: splitMethod == SplitMethod.Ratio ? s.Ratio : null));
            }
        }

        if (splits.Count == 0)
        {
            if (matchedGroup is not null)
            {
                splits = matchedGroup.Members
                    .Where(m => m.Status == GroupMemberStatus.Active)
                    .Select(m => new ExpenseSplitInputDto(m.UserId))
                    .ToList();
            }
            else
            {
                splits.Add(new ExpenseSplitInputDto(actorUserId));
            }

            splitMethod = SplitMethod.Equal;
            warnings.Add("Defaulted to equal split among active participants — please verify before saving.");
        }

        // Validate group membership when groupId is set; if split/payer includes non-group users, clear groupId or warn
        if (matchedGroup is not null)
        {
            var activeMemberIds = matchedGroup.Members
                .Where(m => m.Status == GroupMemberStatus.Active)
                .Select(m => m.UserId)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var allInGroup = payers.All(p => activeMemberIds.Contains(p.UserId)) &&
                             splits.All(s => activeMemberIds.Contains(s.UserId));

            if (!allInGroup)
            {
                warnings.Add($"Some participants are not members of '{matchedGroup.Name}', so this was switched to a friend split.");
                matchedGroup = null;
            }
        }

        // Non-group expense requires the current user to be included when paying/splitting with friends; ensure >=1 split
        if (splitMethod == SplitMethod.Exact && totalMinor > 0)
        {
            var exactSum = splits.Sum(s => s.ExactAmountMinor ?? 0L);
            if (exactSum != totalMinor)
            {
                warnings.Add("Exact split shares did not total the full amount; please review the split amounts.");
            }
        }
        else if (splitMethod == SplitMethod.Percentage)
        {
            var pctSum = splits.Sum(s => s.Percentage ?? 0m);
            if (Math.Abs(pctSum - 100m) > 0.01m)
            {
                warnings.Add("Split percentages did not total 100%; please verify the percentages.");
            }
        }
        else if (splitMethod == SplitMethod.Ratio && splits.Any(s => (s.Ratio ?? 0m) <= 0m))
        {
            splits = splits.Select(s => s with { Ratio = Math.Max(1m, s.Ratio ?? 1m) }).ToList();
        }

        var matchedIds = payers.Select(p => p.UserId)
            .Concat(splits.Select(s => s.UserId))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(uid => new AiResolvedParticipantDto(
                UserId: uid,
                DisplayName: participantNames.GetValueOrDefault(uid, uid),
                RoleHint: uid == actorUserId ? "you" : null))
            .ToList();

        var confidence = Math.Clamp(payload.Confidence, 0m, 1m);
        var summary = string.IsNullOrWhiteSpace(payload.AssistantSummary)
            ? $"Parsed \"{description}\" ({currency} {(totalMinor / 100m):0.##}) split {splitMethod.ToString().ToLowerInvariant()} across {splits.Count} {(splits.Count == 1 ? "person" : "people")}."
            : payload.AssistantSummary.Trim();

        return new ParsedExpenseDraftDto(
            GroupId: matchedGroup?.Id,
            GroupName: matchedGroup?.Name,
            Description: description,
            TotalAmountMinor: totalMinor,
            Currency: currency,
            ExpenseDate: expenseDate,
            Category: category,
            Notes: string.IsNullOrWhiteSpace(payload.Notes) ? null : payload.Notes.Trim(),
            SplitMethod: splitMethod,
            Payers: payers,
            Splits: splits,
            Confidence: confidence,
            AssistantSummary: summary,
            Warnings: warnings,
            MatchedParticipants: matchedIds);
    }

    private static string? FirstNonEmpty(params string?[] candidates)
    {
        foreach (var candidate in candidates)
        {
            if (!string.IsNullOrWhiteSpace(candidate))
            {
                return candidate.Trim();
            }
        }

        return null;
    }

    private static string StripCodeFences(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        var trimmed = raw.Trim();
        if (trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            var firstNewLine = trimmed.IndexOf('\n');
            if (firstNewLine >= 0)
            {
                trimmed = trimmed[(firstNewLine + 1)..];
            }

            if (trimmed.EndsWith("```", StringComparison.Ordinal))
            {
                trimmed = trimmed[..^3];
            }
        }

        return trimmed.Trim();
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength].TrimEnd();

    private sealed record ResolvedFoundryConfig(
        bool IsConfigured,
        Uri? EndpointUri,
        string? ApiKey,
        string DeploymentName,
        bool UseManagedIdentity,
        string? StatusMessage);

    private sealed class AgentExpensePayload
    {
        public string? GroupId { get; set; }
        public string? Description { get; set; }
        public decimal AmountMajor { get; set; }
        public string? Currency { get; set; }
        public string? ExpenseDate { get; set; }
        public string? Category { get; set; }
        public string? Notes { get; set; }
        public string? SplitMethod { get; set; }
        public List<AgentPayerPayload>? Payers { get; set; }
        public List<AgentSplitPayload>? Splits { get; set; }
        public decimal Confidence { get; set; } = 0.85m;
        public string? AssistantSummary { get; set; }
        public List<string>? Warnings { get; set; }
    }

    private sealed class AgentPayerPayload
    {
        public string UserId { get; set; } = string.Empty;
        public decimal AmountMajor { get; set; }
    }

    private sealed class AgentSplitPayload
    {
        public string UserId { get; set; } = string.Empty;
        public decimal? ExactAmountMajor { get; set; }
        public decimal? Percentage { get; set; }
        public decimal? Ratio { get; set; }
    }
}
