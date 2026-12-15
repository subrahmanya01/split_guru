using System.ComponentModel.DataAnnotations;
using SplitGuru.Domain.Enums;

namespace SplitGuru.Application.DTOs;

public sealed record ParseAiExpenseRequest(
    [Required, MinLength(2), MaxLength(2000)] string Input,
    string? DefaultGroupId = null,
    [MaxLength(16)] string? InputMode = "text");

public sealed record AiStatusDto(
    bool Configured,
    string Model,
    string Provider,
    string? Message = null);

public sealed record AiResolvedParticipantDto(
    string UserId,
    string DisplayName,
    string? RoleHint = null);

public sealed record ParsedExpenseDraftDto(
    string? GroupId,
    string? GroupName,
    string Description,
    long TotalAmountMinor,
    string Currency,
    string ExpenseDate,
    ExpenseCategory Category,
    string? Notes,
    SplitMethod SplitMethod,
    List<ExpensePayerInputDto> Payers,
    List<ExpenseSplitInputDto> Splits,
    decimal Confidence,
    string AssistantSummary,
    List<string> Warnings,
    List<AiResolvedParticipantDto> MatchedParticipants);
