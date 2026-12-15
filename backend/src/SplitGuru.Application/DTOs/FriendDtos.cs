using System.ComponentModel.DataAnnotations;
using SplitGuru.Domain.Enums;

namespace SplitGuru.Application.DTOs;

public sealed record SendFriendRequestDto(
    [Required] string TargetUserId);

public sealed record FriendDto(
    string UserId,
    string DisplayName,
    string Email,
    string? ProfileImageUrl,
    FriendshipStatus Status,
    DateTimeOffset Since);

public sealed record FriendRequestDto(
    string RequestId,
    string UserId,
    string DisplayName,
    string Email,
    string? ProfileImageUrl,
    FriendshipDirection Direction,
    FriendshipStatus Status,
    DateTimeOffset CreatedAt);

public sealed record FriendBalanceExplanationDto(
    string SourceType,
    string SourceId,
    string? GroupId,
    string? GroupName,
    string Date,
    string Description,
    string Currency,
    long ImpactMinor);

public sealed record FriendCurrencyBalanceDto(
    string Currency,
    long NetBalanceMinor,
    List<FriendBalanceExplanationDto> Explanations);

public sealed record FriendDetailBalanceDto(
    UserSummaryDto Friend,
    bool AreFriends,
    List<FriendCurrencyBalanceDto> BalancesByCurrency);
