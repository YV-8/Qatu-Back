using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace qatu_Backend.Bussiness.Dtos;

public sealed class LoginRequestDto
{
    [Required]
    [EmailAddress]
    public string Email { get; init; } = string.Empty;

    [Required]
    public string Password { get; init; } = string.Empty;
}

public sealed class LoginResponseDto
{
    public required string Token { get; init; }
    public required UserDto User { get; init; }
}

public sealed class RegisterRequestDto
{
    [Required]
    [EmailAddress]
    public string Email { get; init; } = string.Empty;

    [Required]
    public string Password { get; init; } = string.Empty;

    [StringLength(100)]
    public string? Name { get; init; }
}

public sealed class RegisterResponseDto
{
    public required bool RequiresEmailConfirmation { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Token { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public UserDto? User { get; init; }
}

public sealed class UserDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Role { get; init; } = "buyer";

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Email { get; init; }

    public DateTime CreatedAt { get; init; }
}

public sealed class UserPageDto
{
    public required IReadOnlyCollection<UserDto> Data { get; init; }
    public required PaginationMetaDto Meta { get; init; }
}

/// <summary>Represents the authenticated user's complete profile.</summary>
public sealed record CurrentUserProfileDto(
    Guid Id,
    string DisplayName,
    string Role,
    string? Email,
    string? PhoneNumber,
    string? AvatarUrl,
    bool IsActive,
    bool IsSeller,
    DateTimeOffset CreatedAt,
    SellerStoreDto? Store);

/// <summary>Represents the seller store associated with a user.</summary>
public sealed record SellerStoreDto(
    Guid Id,
    string Title,
    string PhoneNumber,
    string? Description,
    string Status,
    IReadOnlyCollection<SellerSocialNetworkDto> SocialNetworks,
    RatingSummaryDto? Rating = null);

public sealed class PaginationMetaDto
{
    public int Page { get; init; }
    public int Limit { get; init; }
    public int Total { get; init; }
}
