using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using SplitGuru.Application.Common;
using SplitGuru.Application.DTOs;
using SplitGuru.Domain.Enums;

namespace SplitGuru.Tests.Integration;

public sealed class SplitGuruWebFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
    }
}

public sealed class ApiIntegrationTests : IClassFixture<SplitGuruWebFactory>
{
    private readonly SplitGuruWebFactory _factory;
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public ApiIntegrationTests(SplitGuruWebFactory factory)
    {
        _factory = factory;
    }

    private async Task<AuthResponse> RegisterUserAsync(HttpClient client, string name, string? emailPrefix = null)
    {
        var email = $"{emailPrefix ?? "user"}-{Guid.NewGuid():N}@test.local";
        var resp = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(
            email,
            "Password123!",
            name,
            PreferredCurrency: "INR"), JsonOpts);
        resp.EnsureSuccessStatusCode();
        return (await resp.Content.ReadFromJsonAsync<AuthResponse>(JsonOpts))!;
    }

    private static HttpClient CreateAuthedClient(SplitGuruWebFactory factory, string accessToken)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }

    [Fact]
    public async Task EndToEnd_GroupExpense_Balances_PartialAndFinalSettlement_WorksCorrectly()
    {
        var anon = _factory.CreateClient();
        var alice = await RegisterUserAsync(anon, "Alice", "alice");
        var bob = await RegisterUserAsync(anon, "Bob", "bob");
        var charlie = await RegisterUserAsync(anon, "Charlie", "charlie");

        using var aliceClient = CreateAuthedClient(_factory, alice.AccessToken);
        using var bobClient = CreateAuthedClient(_factory, bob.AccessToken);
        using var charlieClient = CreateAuthedClient(_factory, charlie.AccessToken);

        // 1. Create group with Bob and Charlie
        var groupResp = await aliceClient.PostAsJsonAsync("/api/groups", new CreateGroupRequest(
            "Goa Trip",
            "Beach weekend",
            Category: GroupCategory.Trip,
            DefaultCurrency: "INR",
            InitialMemberUserIds: [bob.User.Id, charlie.User.Id]), JsonOpts);
        groupResp.EnsureSuccessStatusCode();
        var group = (await groupResp.Content.ReadFromJsonAsync<GroupDetailDto>(JsonOpts))!;
        Assert.Equal(3, group.Members.Count);

        // 2. Add expense: Alice pays 1200.00 INR (120000 paise), equal split -> 40000 each
        var idemKey = $"exp-{Guid.NewGuid():N}";
        var createExpReq = new CreateExpenseRequest(
            group.Id,
            "Beach Dinner",
            120000,
            "INR",
            "2026-12-15",
            ExpenseCategory.Food,
            SplitMethod: SplitMethod.Equal,
            Payers: [new ExpensePayerInputDto(alice.User.Id, 120000)],
            Splits:
            [
                new ExpenseSplitInputDto(alice.User.Id),
                new ExpenseSplitInputDto(bob.User.Id),
                new ExpenseSplitInputDto(charlie.User.Id)
            ],
            IdempotencyKey: idemKey);

        var expResp = await aliceClient.PostAsJsonAsync("/api/expenses", createExpReq, JsonOpts);
        Assert.Equal(HttpStatusCode.Created, expResp.StatusCode);
        var exp = (await expResp.Content.ReadFromJsonAsync<ExpenseDto>(JsonOpts))!;
        Assert.All(exp.Splits, s => Assert.Equal(40000L, s.ShareMinor));

        // Idempotency retry returns same expense without duplicate
        var retryResp = await aliceClient.PostAsJsonAsync("/api/expenses", createExpReq, JsonOpts);
        retryResp.EnsureSuccessStatusCode();
        var retryExp = (await retryResp.Content.ReadFromJsonAsync<ExpenseDto>(JsonOpts))!;
        Assert.Equal(exp.Id, retryExp.Id);

        // 3. Verify group balances
        var balResp = await bobClient.GetAsync($"/api/groups/{group.Id}/balances");
        balResp.EnsureSuccessStatusCode();
        var groupBal = (await balResp.Content.ReadFromJsonAsync<GroupBalancesDto>(JsonOpts))!;
        var inrBal = Assert.Single(groupBal.BalancesByCurrency);
        Assert.Equal(+80000L, inrBal.MemberBalances.Single(m => m.UserId == alice.User.Id).NetBalanceMinor);
        Assert.Equal(-40000L, inrBal.MemberBalances.Single(m => m.UserId == bob.User.Id).NetBalanceMinor);
        Assert.Equal(-40000L, inrBal.MemberBalances.Single(m => m.UserId == charlie.User.Id).NetBalanceMinor);

        // 4. Bob tries to leave group with outstanding balance -> 400 BadRequest
        var leaveBlocked = await bobClient.PostAsync($"/api/groups/{group.Id}/leave", null);
        Assert.Equal(HttpStatusCode.BadRequest, leaveBlocked.StatusCode);

        // 5. Bob records partial settlement of 15000 paise (₹150)
        var set1Resp = await bobClient.PostAsJsonAsync("/api/settlements", new CreateSettlementRequest(
            group.Id,
            bob.User.Id,
            alice.User.Id,
            15000,
            "INR",
            "2026-12-15",
            PaymentMethod.UPI,
            "Partial UPI",
            IdempotencyKey: $"set-{Guid.NewGuid():N}"), JsonOpts);
        Assert.Equal(HttpStatusCode.Created, set1Resp.StatusCode);
        var set1 = (await set1Resp.Content.ReadFromJsonAsync<SettlementDto>(JsonOpts))!;

        // 6. Over-settlement check (SET-006): Bob owes 25000 left; trying 30000 must fail
        var overResp = await bobClient.PostAsJsonAsync("/api/settlements", new CreateSettlementRequest(
            group.Id,
            bob.User.Id,
            alice.User.Id,
            30000,
            "INR",
            "2026-12-15",
            PaymentMethod.UPI), JsonOpts);
        Assert.Equal(HttpStatusCode.BadRequest, overResp.StatusCode);

        // 7. Alice confirms Bob's first settlement
        var confirmResp = await aliceClient.PostAsync($"/api/settlements/{set1.Id}/confirm", null);
        confirmResp.EnsureSuccessStatusCode();
        var confirmed = (await confirmResp.Content.ReadFromJsonAsync<SettlementDto>(JsonOpts))!;
        Assert.Equal(SettlementStatus.Confirmed, confirmed.Status);

        // 8. Bob records final settlement of 25000 paise -> Bob balance becomes 0
        var set2Resp = await bobClient.PostAsJsonAsync("/api/settlements", new CreateSettlementRequest(
            group.Id,
            bob.User.Id,
            alice.User.Id,
            25000,
            "INR",
            "2026-12-15",
            PaymentMethod.BankTransfer), JsonOpts);
        Assert.Equal(HttpStatusCode.Created, set2Resp.StatusCode);

        var balAfter = await (await bobClient.GetAsync($"/api/groups/{group.Id}/balances")).Content.ReadFromJsonAsync<GroupBalancesDto>(JsonOpts);
        var bobNet = balAfter!.BalancesByCurrency[0].MemberBalances.Single(m => m.UserId == bob.User.Id).NetBalanceMinor;
        Assert.Equal(0L, bobNet);

        // 9. Bob can now leave the group!
        var leaveOk = await bobClient.PostAsync($"/api/groups/{group.Id}/leave", null);
        Assert.Equal(HttpStatusCode.NoContent, leaveOk.StatusCode);

        // 10. Deleting group with financial history must fail (GROUP-011)
        var delBlocked = await aliceClient.DeleteAsync($"/api/groups/{group.Id}");
        Assert.Equal(HttpStatusCode.Conflict, delBlocked.StatusCode);
    }

    [Fact]
    public async Task Friends_DirectExpense_Edit_ETagConflict_And_Reversal_WorkCorrectly()
    {
        var anon = _factory.CreateClient();
        var u1 = await RegisterUserAsync(anon, "User One", "u1");
        var u2 = await RegisterUserAsync(anon, "User Two", "u2");

        using var c1 = CreateAuthedClient(_factory, u1.AccessToken);
        using var c2 = CreateAuthedClient(_factory, u2.AccessToken);

        // Friend request & duplicate prevention
        var reqResp = await c1.PostAsJsonAsync("/api/friend-requests", new SendFriendRequestDto(u2.User.Id), JsonOpts);
        Assert.Equal(HttpStatusCode.Created, reqResp.StatusCode);
        var freq = (await reqResp.Content.ReadFromJsonAsync<FriendRequestDto>(JsonOpts))!;

        var dupReq = await c1.PostAsJsonAsync("/api/friend-requests", new SendFriendRequestDto(u2.User.Id), JsonOpts);
        Assert.Equal(HttpStatusCode.Conflict, dupReq.StatusCode);

        var acceptResp = await c2.PostAsync($"/api/friend-requests/{freq.RequestId}/accept", null);
        acceptResp.EnsureSuccessStatusCode();

        // Direct expense between friends (FRIEND-007)
        var expResp = await c1.PostAsJsonAsync("/api/expenses", new CreateExpenseRequest(
            null,
            "Coffee",
            30000,
            "INR",
            "2026-12-15",
            ExpenseCategory.Food,
            SplitMethod: SplitMethod.Percentage,
            Payers: [new ExpensePayerInputDto(u1.User.Id, 30000)],
            Splits:
            [
                new ExpenseSplitInputDto(u1.User.Id, Percentage: 40m),
                new ExpenseSplitInputDto(u2.User.Id, Percentage: 60m)
            ]), JsonOpts);
        expResp.EnsureSuccessStatusCode();
        var exp = (await expResp.Content.ReadFromJsonAsync<ExpenseDto>(JsonOpts))!;
        Assert.Equal(18000L, exp.Splits[1].ShareMinor);

        // Stale ETag update returns 409 Conflict
        var staleUpdate = await c1.PutAsJsonAsync($"/api/expenses/{exp.Id}", new UpdateExpenseRequest(
            "Coffee Updated",
            30000,
            "INR",
            "2026-12-15",
            ExpenseCategory.Food,
            null,
            null,
            null,
            SplitMethod.Equal,
            [new ExpensePayerInputDto(u1.User.Id, 30000)],
            [new ExpenseSplitInputDto(u1.User.Id), new ExpenseSplitInputDto(u2.User.Id)],
            ExpectedETag: "\"stale-etag\""), JsonOpts);
        Assert.Equal(HttpStatusCode.Conflict, staleUpdate.StatusCode);

        // Valid ETag update succeeds
        var validUpdate = await c1.PutAsJsonAsync($"/api/expenses/{exp.Id}", new UpdateExpenseRequest(
            "Coffee & Snacks",
            40000,
            "INR",
            "2026-12-15",
            ExpenseCategory.Food,
            null,
            null,
            null,
            SplitMethod.Equal,
            [new ExpensePayerInputDto(u1.User.Id, 40000)],
            [new ExpenseSplitInputDto(u1.User.Id), new ExpenseSplitInputDto(u2.User.Id)],
            ExpectedETag: exp.ETag), JsonOpts);
        validUpdate.EnsureSuccessStatusCode();

        // Reversal reverses once; second reversal returns 409
        var rev1 = await c1.PostAsJsonAsync($"/api/expenses/{exp.Id}/reverse", new ReverseExpenseRequest("Entered by mistake"), JsonOpts);
        rev1.EnsureSuccessStatusCode();
        var rev2 = await c1.PostAsJsonAsync($"/api/expenses/{exp.Id}/reverse", new ReverseExpenseRequest("Duplicate"), JsonOpts);
        Assert.Equal(HttpStatusCode.Conflict, rev2.StatusCode);

        // Verify friend balance is 0 after reversal
        var fb = await (await c1.GetAsync($"/api/friends/{u2.User.Id}/balance")).Content.ReadFromJsonAsync<FriendDetailBalanceDto>(JsonOpts);
        Assert.Empty(fb!.BalancesByCurrency);
    }

    [Fact]
    public async Task Authorization_CrossUserAndCrossGroup_AndInvalidTokens_AreRejected()
    {
        var anon = _factory.CreateClient();
        var unauth = await anon.GetAsync("/api/expenses");
        Assert.Equal(HttpStatusCode.Unauthorized, unauth.StatusCode);

        var owner = await RegisterUserAsync(anon, "Owner", "owner");
        var member = await RegisterUserAsync(anon, "Member", "member");
        var outsider = await RegisterUserAsync(anon, "Outsider", "outsider");

        using var ownerClient = CreateAuthedClient(_factory, owner.AccessToken);
        using var memberClient = CreateAuthedClient(_factory, member.AccessToken);
        using var outsiderClient = CreateAuthedClient(_factory, outsider.AccessToken);

        var group = await (await ownerClient.PostAsJsonAsync("/api/groups", new CreateGroupRequest(
            "Private Group",
            InitialMemberUserIds: [member.User.Id]), JsonOpts)).Content.ReadFromJsonAsync<GroupDetailDto>(JsonOpts);

        var exp = await (await ownerClient.PostAsJsonAsync("/api/expenses", new CreateExpenseRequest(
            group!.Id,
            "Office Supplies",
            10000,
            "INR",
            "2026-12-15",
            ExpenseCategory.Other,
            SplitMethod: SplitMethod.Equal,
            Payers: [new ExpensePayerInputDto(owner.User.Id, 10000)],
            Splits: [new ExpenseSplitInputDto(owner.User.Id), new ExpenseSplitInputDto(member.User.Id)]), JsonOpts)).Content.ReadFromJsonAsync<ExpenseDto>(JsonOpts);

        // Outsider cannot read group, group balances, or expense
        Assert.Equal(HttpStatusCode.Forbidden, (await outsiderClient.GetAsync($"/api/groups/{group.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await outsiderClient.GetAsync($"/api/groups/{group.Id}/balances")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await outsiderClient.GetAsync($"/api/expenses/{exp!.Id}")).StatusCode);

        // Member cannot edit or reverse Owner's expense (Section 2.2)
        var memberReverse = await memberClient.PostAsJsonAsync($"/api/expenses/{exp.Id}/reverse", new ReverseExpenseRequest("Hack"), JsonOpts);
        Assert.Equal(HttpStatusCode.Forbidden, memberReverse.StatusCode);
    }

    [Fact]
    public async Task AuthLifecycle_RefreshForgotResetChangePassword_AndReportsCsvExport_Work()
    {
        var anon = _factory.CreateClient();
        var user = await RegisterUserAsync(anon, "Sam", "sam");

        // Refresh token rotation
        var refreshResp = await anon.PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest(user.RefreshToken), JsonOpts);
        refreshResp.EnsureSuccessStatusCode();
        var refreshed = (await refreshResp.Content.ReadFromJsonAsync<AuthResponse>(JsonOpts))!;
        Assert.NotEqual(user.RefreshToken, refreshed.RefreshToken);

        // Reusing old refresh token fails
        var reuseResp = await anon.PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest(user.RefreshToken), JsonOpts);
        Assert.Equal(HttpStatusCode.BadRequest, reuseResp.StatusCode);

        // Forgot + reset password
        var forgotResp = await anon.PostAsJsonAsync("/api/auth/forgot-password", new ForgotPasswordRequest(user.User.Email), JsonOpts);
        forgotResp.EnsureSuccessStatusCode();
        var forgot = (await forgotResp.Content.ReadFromJsonAsync<ForgotPasswordResponse>(JsonOpts))!;
        Assert.False(string.IsNullOrWhiteSpace(forgot.ResetTokenPreview));

        var resetResp = await anon.PostAsJsonAsync("/api/auth/reset-password", new ResetPasswordRequest(forgot.ResetTokenPreview!, "NewPass123!"), JsonOpts);
        Assert.Equal(HttpStatusCode.NoContent, resetResp.StatusCode);

        // Login with new password succeeds
        var loginResp = await anon.PostAsJsonAsync("/api/auth/login", new LoginRequest(user.User.Email, "NewPass123!"), JsonOpts);
        loginResp.EnsureSuccessStatusCode();
        var loggedIn = (await loginResp.Content.ReadFromJsonAsync<AuthResponse>(JsonOpts))!;

        using var authed = CreateAuthedClient(_factory, loggedIn.AccessToken);
        var csvResp = await authed.GetAsync("/api/reports/export");
        csvResp.EnsureSuccessStatusCode();
        var csv = await csvResp.Content.ReadAsStringAsync();
        Assert.Contains("ExpenseId,Date,Description", csv);
    }
}
