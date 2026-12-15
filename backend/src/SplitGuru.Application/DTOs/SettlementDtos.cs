using System.ComponentModel.DataAnnotations;
using SplitGuru.Domain.Enums;

namespace SplitGuru.Application.DTOs;

public sealed record CreateSettlementRequest(
    string? GroupId,
    [Required] string PayerUserId,
    [Required] string RecipientUserId,
    [Range(1, long.MaxValue)] long AmountMinor,
    [MaxLength(10)] string Currency = "INR",
    [Required] string SettlementDate = "",
    PaymentMethod PaymentMethod = PaymentMethod.UPI,
    [MaxLength(500)] string? Notes = null,
    [MaxLength(128)] string? IdempotencyKey = null);

public sealed record DisputeSettlementRequest(
    [Required, MinLength(3), MaxLength(500)] string Reason);

public sealed record ReverseSettlementRequest(
    [Required, MinLength(3), MaxLength(500)] string Reason);

public sealed record SettlementDto(
    string Id,
    string? GroupId,
    string? GroupName,
    string PayerUserId,
    string PayerName,
    string RecipientUserId,
    string RecipientName,
    long AmountMinor,
    string Currency,
    string SettlementDate,
    PaymentMethod PaymentMethod,
    string? Notes,
    SettlementStatus Status,
    string CreatedByUserId,
    string? ConfirmedByUserId,
    DateTimeOffset? ConfirmedAt,
    string? DisputeReason,
    DateTimeOffset? DisputedAt,
    string? ReversalReason,
    DateTimeOffset? ReversedAt,
    DateTimeOffset CreatedAt,
    string? ETag);

public sealed record SettlementFilterQuery(
    string? GroupId = null,
    string? FriendUserId = null,
    SettlementStatus? Status = null,
    int PageSize = 25,
    string? ContinuationToken = null);
