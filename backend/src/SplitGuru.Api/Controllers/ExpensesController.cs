using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SplitGuru.Api.Extensions;
using SplitGuru.Application.Common;
using SplitGuru.Application.DTOs;
using SplitGuru.Application.Services;
using SplitGuru.Domain.Enums;

namespace SplitGuru.Api.Controllers;

[ApiController]
[Authorize]
public sealed class ExpensesController : ControllerBase
{
    private readonly ExpenseService _expenses;

    public ExpensesController(ExpenseService expenses)
    {
        _expenses = expenses;
    }

    [HttpPost("/api/expenses/preview-split")]
    [HttpPost("/api/v1/expenses/preview-split")]
    public ActionResult<SplitPreviewDto> PreviewSplit([FromBody] SplitPreviewRequest request)
    {
        return Ok(_expenses.PreviewSplit(request));
    }

    [HttpGet("/api/expenses")]
    [HttpGet("/api/v1/expenses")]
    public async Task<ActionResult<PagedResult<ExpenseDto>>> ListExpenses(
        [FromQuery] string? groupId = null,
        [FromQuery] string? friendUserId = null,
        [FromQuery] string? payerUserId = null,
        [FromQuery] string? participantUserId = null,
        [FromQuery] ExpenseCategory? category = null,
        [FromQuery] string? fromDate = null,
        [FromQuery] string? toDate = null,
        [FromQuery] string? search = null,
        [FromQuery] bool includeReversed = false,
        [FromQuery] int pageSize = 25,
        [FromQuery] string? continuationToken = null,
        CancellationToken ct = default)
    {
        var filter = new ExpenseFilterQuery(
            groupId, friendUserId, payerUserId, participantUserId, category,
            fromDate, toDate, search, includeReversed, pageSize, continuationToken);

        return Ok(await _expenses.ListExpensesAsync(User.GetRequiredUserId(), filter, ct));
    }

    [HttpPost("/api/expenses")]
    [HttpPost("/api/v1/expenses")]
    public async Task<ActionResult<ExpenseDto>> CreateExpense(
        [FromBody] CreateExpenseRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? headerIdemKey,
        CancellationToken ct)
    {
        var effectiveRequest = string.IsNullOrWhiteSpace(request.IdempotencyKey) && !string.IsNullOrWhiteSpace(headerIdemKey)
            ? request with { IdempotencyKey = headerIdemKey }
            : request;

        var created = await _expenses.CreateExpenseAsync(User.GetRequiredUserId(), effectiveRequest, ct);
        return Created($"/api/expenses/{created.Id}", created);
    }

    [HttpGet("/api/expenses/{expenseId}")]
    [HttpGet("/api/v1/expenses/{expenseId}")]
    public async Task<ActionResult<ExpenseDetailDto>> GetExpenseDetail(string expenseId, CancellationToken ct)
    {
        return Ok(await _expenses.GetExpenseDetailAsync(User.GetRequiredUserId(), expenseId, ct));
    }

    [HttpPut("/api/expenses/{expenseId}")]
    [HttpPut("/api/v1/expenses/{expenseId}")]
    public async Task<ActionResult<ExpenseDto>> UpdateExpense(
        string expenseId,
        [FromBody] UpdateExpenseRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatchETag,
        CancellationToken ct)
    {
        var effectiveRequest = string.IsNullOrWhiteSpace(request.ExpectedETag) && !string.IsNullOrWhiteSpace(ifMatchETag)
            ? request with { ExpectedETag = ifMatchETag }
            : request;

        return Ok(await _expenses.UpdateExpenseAsync(User.GetRequiredUserId(), expenseId, effectiveRequest, ct));
    }

    [HttpPost("/api/expenses/{expenseId}/reverse")]
    [HttpPost("/api/v1/expenses/{expenseId}/reverse")]
    public async Task<ActionResult<ExpenseDto>> ReverseExpense(
        string expenseId,
        [FromBody] ReverseExpenseRequest? request,
        CancellationToken ct)
    {
        return Ok(await _expenses.ReverseExpenseAsync(
            User.GetRequiredUserId(),
            expenseId,
            request ?? new ReverseExpenseRequest(),
            ct));
    }
}
