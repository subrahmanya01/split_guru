using SplitGuru.Domain.Enums;

namespace SplitGuru.Application.DTOs;

public sealed record CurrencyTotalsDto(
    string Currency,
    long TotalOwedToUserMinor,
    long TotalUserOwesMinor,
    long NetBalanceMinor);

public sealed record FriendBalanceSummaryDto(
    string UserId,
    string DisplayName,
    string Email,
    string? ProfileImageUrl,
    string Currency,
    long NetBalanceMinor);

public sealed record GroupBalanceSummaryDto(
    string GroupId,
    string GroupName,
    string Currency,
    long NetBalanceMinor);

public sealed record UserBalancesOverviewDto(
    List<CurrencyTotalsDto> TotalsByCurrency,
    List<FriendBalanceSummaryDto> FriendBalances,
    List<GroupBalanceSummaryDto> GroupBalances,
    DateTimeOffset? ProjectionRebuiltAt);

public sealed record GroupMemberBalanceDto(
    string UserId,
    string DisplayName,
    string Email,
    long PaidMinor,
    long ShareMinor,
    long SettlementPaidMinor,
    long SettlementReceivedMinor,
    long NetBalanceMinor);

public sealed record PairwiseBalanceDto(
    string UserAId,
    string UserAName,
    string UserBId,
    string UserBName,
    string Currency,
    long NetAmountMinor);

public sealed record SimplifiedDebtDto(
    string FromUserId,
    string FromUserName,
    string ToUserId,
    string ToUserName,
    string Currency,
    long AmountMinor);

public sealed record GroupCurrencyBalancesDto(
    string Currency,
    List<GroupMemberBalanceDto> MemberBalances,
    List<PairwiseBalanceDto> PairwiseBalances,
    List<SimplifiedDebtDto> SimplifiedDebts);

public sealed record GroupBalancesDto(
    string GroupId,
    string GroupName,
    List<GroupCurrencyBalancesDto> BalancesByCurrency);

public sealed record DashboardDto(
    List<CurrencyTotalsDto> TotalsByCurrency,
    List<FriendBalanceSummaryDto> FriendBalances,
    List<GroupBalanceSummaryDto> GroupBalances,
    List<ExpenseDto> RecentExpenses,
    List<SettlementDto> RecentSettlements,
    List<GroupDto> ActiveGroups);

public sealed record MonthlyReportRowDto(
    string Month,
    string Currency,
    int ExpenseCount,
    long TotalSpentMinor,
    long UserShareMinor,
    long UserPaidMinor);

public sealed record CategoryReportRowDto(
    ExpenseCategory Category,
    string Currency,
    int ExpenseCount,
    long TotalSpentMinor,
    long UserShareMinor);

public sealed record GroupReportRowDto(
    string GroupId,
    string GroupName,
    string Currency,
    int ExpenseCount,
    long TotalSpentMinor,
    long UserShareMinor);

public sealed record ReportSummaryDto(
    List<MonthlyReportRowDto> Monthly,
    List<CategoryReportRowDto> Categories,
    List<GroupReportRowDto> Groups,
    List<CurrencyTotalsDto> PaidByMeTotals);

public sealed record AuditEventDto(
    string Id,
    string AggregateId,
    string AggregateType,
    string Action,
    string ActorUserId,
    string ActorName,
    string Summary,
    string? MetadataJson,
    DateTimeOffset CreatedAt);

public sealed record GlobalSearchResultDto(
    List<ExpenseDto> Expenses,
    List<GroupDto> Groups,
    List<FriendDto> Friends);

public sealed record AdminUserDto(
    string Id,
    string Email,
    string DisplayName,
    UserRole Role,
    bool IsActive,
    bool IsSuspended,
    bool EmailVerified,
    DateTimeOffset CreatedAt);

public sealed record AdminSuspendUserRequest(
    bool Suspend,
    string? Reason = null);
