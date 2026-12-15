namespace SplitGuru.Infrastructure.Configuration;

public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>"Postgres" or "InMemory".</summary>
    public string Provider { get; set; } = "Postgres";
    public string? ConnectionString { get; set; }
    public bool AutoCreateSchema { get; set; } = true;
}

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "SplitGuru";
    public string Audience { get; set; } = "SplitGuru.Client";
    public string SigningKey { get; set; } = "SplitGuru-Dev-Super-Secret-Signing-Key-At-Least-32-Chars!";
    public int AccessTokenMinutes { get; set; } = 60;
    public bool ExposeResetTokenPreview { get; set; } = false;
}

public sealed class AzureFoundryOptions
{
    public const string SectionName = "AzureFoundry";

    /// <summary>Azure AI Foundry or Azure OpenAI endpoint URL.</summary>
    public string? Endpoint { get; set; }

    /// <summary>API key for Azure AI Foundry / Azure OpenAI (optional when UseManagedIdentity is true).</summary>
    public string? ApiKey { get; set; }

    /// <summary>Model deployment name in Azure AI Foundry (defaults to gpt-4.1-mini).</summary>
    public string? DeploymentName { get; set; }

    /// <summary>When true and ApiKey is empty, authenticate using DefaultAzureCredential.</summary>
    public bool UseManagedIdentity { get; set; } = false;
}
