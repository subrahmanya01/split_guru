using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SplitGuru.Api.Extensions;
using SplitGuru.Application.DTOs;
using SplitGuru.Application.Interfaces;

namespace SplitGuru.Api.Controllers;

[ApiController]
[Authorize]
public sealed class AiExpensesController : ControllerBase
{
    private readonly IAiExpenseAssistantService _assistant;

    public AiExpensesController(IAiExpenseAssistantService assistant)
    {
        _assistant = assistant;
    }

    [HttpGet("/api/ai/status")]
    [HttpGet("/api/v1/ai/status")]
    public ActionResult<AiStatusDto> GetStatus()
    {
        return Ok(_assistant.GetStatus());
    }

    [HttpPost("/api/ai/expenses/parse")]
    [HttpPost("/api/v1/ai/expenses/parse")]
    public async Task<ActionResult<ParsedExpenseDraftDto>> ParseExpense(
        [FromBody] ParseAiExpenseRequest request,
        CancellationToken ct)
    {
        var draft = await _assistant.ParseExpenseAsync(User.GetRequiredUserId(), request, ct);
        return Ok(draft);
    }
}
