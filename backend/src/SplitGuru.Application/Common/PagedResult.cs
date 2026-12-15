namespace SplitGuru.Application.Common;

public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    string? ContinuationToken,
    bool HasMore,
    int? TotalCount = null);
