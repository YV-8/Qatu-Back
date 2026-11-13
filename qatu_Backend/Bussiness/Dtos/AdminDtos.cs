namespace qatu_Backend.Bussiness.Dtos;

public sealed class SellerRequestDto
{
    public int Id { get; init; }
    public Guid UserId { get; init; }
    public string UserName { get; init; } = string.Empty;
    public DateTime DateRequest { get; init; }
    public string Status { get; init; } = "PENDING";
}

public sealed class SellerRequestPageDto
{
    public required IReadOnlyCollection<SellerRequestDto> Data { get; init; }
    public required PaginationMetaDto Meta { get; init; }
}

public sealed class UpdateUserRequestDto
{
    public string? Name { get; init; }
    public string? Role { get; init; }
}

public sealed class DashboardStatsDto
{
    public int Buyers { get; init; }
    public int Sellers { get; init; }
    public int Products { get; init; }
    public int Clients { get; init; }
}
