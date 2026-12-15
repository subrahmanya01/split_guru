using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SplitGuru.Api.Extensions;
using SplitGuru.Application.Common;
using SplitGuru.Application.DTOs;
using SplitGuru.Application.Services;
using SplitGuru.Domain.Entities;
using SplitGuru.Domain.Enums;

namespace SplitGuru.Api.Controllers;

[ApiController]
[Authorize]
public sealed class BalancesAndSettlementsController : ControllerBase
{
    private readonly BalanceQueryService _balances;
    private readonly SettlementService _settlements;

    public BalancesAndSettlementsController(BalanceQueryService balances, SettlementService settlements)
    {
        _balances = balances;
        _settlements = settlements;
    }

    [HttpGet("/api/balances/me")]
    [HttpGet("/api/v1/balances/me")]
    public async Task<ActionResult<UserBalancesOverviewDto>> GetMyBalances(CancellationToken ct)
    {
        return Ok(await _balances.GetUserBalancesOverviewAsync(User.GetRequiredUserId(), ct));
    }

    [HttpPost("/api/balances/me/reconcile")]
    [HttpPost("/api/v1/balances/me/reconcile")]
    public async Task<ActionResult<UserBalanceView>> ReconcileMyBalances(CancellationToken ct)
    {
        return Ok(await _balances.ReconcileMyBalancesAsync(User.GetRequiredUserId(), ct));
    }

    [HttpGet("/api/settlements")]
    [HttpGet("/api/v1/settlements")]
    public async Task<ActionResult<PagedResult<SettlementDto>>> ListSettlements(
        [FromQuery] string? groupId = null,
        [FromQuery] string? friendUserId = null,
        [FromQuery] SettlementStatus? status = null,
        [FromQuery] int pageSize = 25,
        [FromQuery] string? continuationToken = null,
        CancellationToken ct = default)
    {
        var filter = new SettlementFilterQuery(groupId, friendUserId, status, pageSize, continuationToken);
        return Ok(await _settlements.ListSettlementsAsync(User.GetRequiredUserId(), filter, ct));
    }

    [HttpPost("/api/settlements")]
    [HttpPost("/api/v1/settlements")]
    public async Task<ActionResult<SettlementDto>> CreateSettlement(
        [FromBody] CreateSettlementRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? headerIdemKey,
        CancellationToken ct)
    {
        var effective = string.IsNullOrWhiteSpace(request.IdempotencyKey) && !string.IsNullOrWhiteSpace(headerIdemKey)
            ? request with { IdempotencyKey = headerIdemKey }
            : request;

        var created = await _settlements.CreateSettlementAsync(User.GetRequiredUserId(), effective, ct);
        return Created($"/api/settlements/{created.Id}", created);
    }

    [HttpGet("/api/settlements/{settlementId}")]
    [HttpGet("/api/v1/settlements/{settlementId}")]
    public async Task<ActionResult<SettlementDto>> GetSettlement(string settlementId, CancellationToken ct)
    {
        return Ok(await _settlements.GetSettlementAsync(User.GetRequiredUserId(), settlementId, ct));
    }

    [HttpPost("/api/settlements/{settlementId}/confirm")]
    [HttpPost("/api/v1/settlements/{settlementId}/confirm")]
    public async Task<ActionResult<SettlementDto>> ConfirmSettlement(string settlementId, CancellationToken ct)
    {
        return Ok(await _settlements.ConfirmSettlementAsync(User.GetRequiredUserId(), settlementId, ct));
    }

    [HttpPost("/api/settlements/{settlementId}/dispute")]
    [HttpPost("/api/v1/settlements/{settlementId}/dispute")]
    public async Task<ActionResult<SettlementDto>> DisputeSettlement(
        string settlementId,
        [FromBody] DisputeSettlementRequest request,
        CancellationToken ct)
    {
        return Ok(await _settlements.DisputeSettlementAsync(User.GetRequiredUserId(), settlementId, request, ct));
    }

    [HttpPost("/api/settlements/{settlementId}/reverse")]
    [HttpPost("/api/v1/settlements/{settlementId}/reverse")]
    public async Task<ActionResult<SettlementDto>> ReverseSettlement(
        string settlementId,
        [FromBody] ReverseSettlementRequest request,
        CancellationToken ct)
    {
        return Ok(await _settlements.ReverseSettlementAsync(User.GetRequiredUserId(), settlementId, request, ct));
    }
}
