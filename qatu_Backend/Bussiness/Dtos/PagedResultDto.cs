namespace qatu_Backend.Bussiness.Dtos;

public sealed class PagedResultDto<T>
{
    public required IReadOnlyCollection<T> Items { get; init; }
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
    public int TotalPages =>
        (int)Math.Ceiling(TotalCount / (double)PageSize);
}
