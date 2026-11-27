namespace qatu_Backend.Bussiness.Dtos;

public sealed record PublicSellerProfileDto(
    Guid SellerId,
    string Name,
    string DisplayName,
    string? Description,
    string? AvatarUrl,
    RatingSummaryDto Rating);
