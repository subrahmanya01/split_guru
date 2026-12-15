using System.ComponentModel.DataAnnotations;
using SplitGuru.Domain.Enums;

namespace SplitGuru.Application.DTOs;

public sealed record ExpensePayerInputDto(
    [Required] string UserId,
    [Range(1, long.MaxValue)] long AmountMinor);

public sealed record ExpenseSplitInputDto(
    [Required] string UserId,
    long? ExactAmountMinor = null,
    decimal? Percentage = null,
    decimal? Ratio = null);

public sealed record CreateExpenseRequest(
    string? GroupId,
    [Required, MinLength(1), MaxLength(200)] string Description,
    [Range(1, long.MaxValue)] long TotalAmountMinor,
    [MaxLength(10)] string Currency = "INR",
    [Required] string ExpenseDate = "",
    ExpenseCategory Category = ExpenseCategory.Other,
    [MaxLength(1000)] string? Notes = null,
    [MaxLength(2048)] string? AttachmentUrl = null,
    [MaxLength(255)] string? AttachmentFileName = null,
    SplitMethod SplitMethod = SplitMethod.Equal,
    [Required, MinLength(1)] List<ExpensePayerInputDto> Payers = null!,
    [Required, MinLength(1)] List<ExpenseSplitInputDto> Splits = null!,
    [MaxLength(128)] string? IdempotencyKey = null);

public sealed record UpdateExpenseRequest(
    [Required, MinLength(1), MaxLength(200)] string Description,
    [Range(1, long.MaxValue)] long TotalAmountMinor,
    [MaxLength(10)] string Currency,
    [Required] string ExpenseDate,
    ExpenseCategory Category,
    [MaxLength(1000)] string? Notes,
    [MaxLength(2048)] string? AttachmentUrl,
    [MaxLength(255)] string? AttachmentFileName,
    SplitMethod SplitMethod,
    [Required, MinLength(1)] List<ExpensePayerInputDto> Payers,
    [Required, MinLength(1)] List<ExpenseSplitInputDto> Splits,
    string? ExpectedETag = null);

public sealed record ReverseExpenseRequest(
    [MaxLength(500)] string? Reason = null);

public sealed record SplitPreviewRequest(
    [Range(1, long.MaxValue)] long TotalAmountMinor,
    SplitMethod SplitMethod,
    [Required, MinLength(1)] List<ExpenseSplitInputDto> Splits);

public sealed record ExpensePayerDto(
    string UserId,
    string DisplayName,
    long AmountMinor);

public sealed record ExpenseSplitDto(
    string UserId,
    string DisplayName,
    long ShareMinor,
    decimal? Percentage,
    decimal? Ratio);

public sealed record SplitPreviewDto(
    long TotalAmountMinor,
    SplitMethod SplitMethod,
    List<ExpenseSplitDto> Splits);

public sealed record ExpenseDto(
    string Id,
    string? GroupId,
    string? GroupName,
    string Description,
    string Currency,
    long TotalAmountMinor,
    string ExpenseDate,
    ExpenseCategory Category,
    string? Notes,
    string? AttachmentUrl,
    string? AttachmentFileName,
    string CreatedByUserId,
    string CreatedByName,
    SplitMethod SplitMethod,
    ExpenseStatus Status,
    List<ExpensePayerDto> Payers,
    List<ExpenseSplitDto> Splits,
    long CurrentUserNetImpactMinor,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    string? ETag);

public sealed record ExpenseDetailDto(
    ExpenseDto Expense,
    List<AuditEventDto> AuditHistory);

public sealed record ExpenseFilterQuery(
    string? GroupId = null,
    string? FriendUserId = null,
    string? PayerUserId = null,
    string? ParticipantUserId = null,
    ExpenseCategory? Category = null,
    string? FromDate = null,
    string? ToDate = null,
    string? Search = null,
    bool IncludeReversed = false,
    int PageSize = 25,
    string? ContinuationToken = null);
