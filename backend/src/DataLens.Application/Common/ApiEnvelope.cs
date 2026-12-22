namespace DataLens.Application.Common;

public sealed record ApiResponse<T>(T Data, object? Meta = null, string? Error = null);

public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int TotalCount,
    int Page,
    int PageSize)
{
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)Math.Max(PageSize, 1));
}
