using SplitGuru.Application.DTOs;

namespace SplitGuru.Application.Interfaces;

public interface IAiExpenseAssistantService
{
    AiStatusDto GetStatus();
    Task<ParsedExpenseDraftDto> ParseExpenseAsync(string actorUserId, ParseAiExpenseRequest request, CancellationToken ct = default);
}
