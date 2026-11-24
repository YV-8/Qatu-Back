namespace qatu_Backend.Bussiness.Dtos;

public sealed class SellerRequestDto
{
    public int Id { get; init; }
    public Guid UserId { get; init; }
    public string UserName { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string PhoneNumber { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public required IReadOnlyCollection<SellerSocialNetworkDto> SocialNetworks { get; init; }
    public DateTime DateRequest { get; init; }
    public string Status { get; init; } = "PENDING";
    public int RejectionCount { get; init; }
    public int RemainingReapplications { get; init; } = 3;
}

public sealed class CreateSellerRequestDto
{
    public string? Title { get; init; }
    public string? PhoneNumber { get; init; }
    public string? Description { get; init; }
    public IReadOnlyCollection<SellerSocialNetworkDto>? SocialNetworks { get; init; }
}

public sealed class SellerSocialNetworkDto
{
    public string? Name { get; init; }
    public string? Url { get; init; }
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

public sealed class AdminUserMetricsDto
{
    public int ActiveSellers { get; init; }
    public int RegisteredUsers { get; init; }
    public int BuyersWithOrders { get; init; }
}

public sealed record RejectSellerRequestDto(string? Reason);

public sealed record SellerRequestStoreSummaryDto(
    Guid Id,
    string Name);

public sealed record SellerRequestDecisionDto(
    int Id,
    string Status,
    Guid DecidedBy,
    DateTime DecidedAt,
    SellerRequestStoreSummaryDto? Store = null);
