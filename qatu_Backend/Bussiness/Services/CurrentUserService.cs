using Microsoft.EntityFrameworkCore;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Bussiness.Services;

public sealed class CurrentUserService(ApplicationDbContext db) : ICurrentUserService
{
    public async Task<CurrentUserProfileDto> GetProfileAsync(
        string externalIdentityId,
        string? email,
        CancellationToken cancellationToken = default)
    {
        var user = await db.Users
            .Include(existing => existing.SellerProfile)
                .ThenInclude(profile => profile!.SocialNetworks)
            .FirstOrDefaultAsync(
                existing => existing.ExternalIdentityId == externalIdentityId,
                cancellationToken);

        if (user is null)
        {
            user = new User
            {
                UserId = Guid.NewGuid(),
                ExternalIdentityId = externalIdentityId,
                DisplayName = email?.Split('@')[0] ?? "Usuario",
                Role = UserRole.Buyer,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };
            db.Users.Add(user);
            await db.SaveChangesAsync(cancellationToken);
        }

        var sellerProfile = user.SellerProfile;
        var isSeller = sellerProfile is { Status: SellerStatus.Approved };
        var role = user.Role == UserRole.Admin
            ? UserRole.Admin
            : isSeller
                ? UserRole.Seller
                : user.Role;

        return new CurrentUserProfileDto(
            user.UserId,
            user.DisplayName,
            role.ToString().ToLowerInvariant(),
            email,
            user.PhoneNumber,
            user.AvatarUrl,
            user.IsActive,
            isSeller,
            new DateTimeOffset(DateTime.SpecifyKind(user.CreatedAt, DateTimeKind.Utc)),
            MapStore(sellerProfile));
    }

    private static SellerStoreDto? MapStore(SellerProfile? sellerProfile) =>
        sellerProfile is null
            ? null
            : new SellerStoreDto(
                sellerProfile.SellerId,
                sellerProfile.Title,
                sellerProfile.PhoneNumber,
                sellerProfile.Description,
                sellerProfile.Status.ToString().ToUpperInvariant(),
                sellerProfile.SocialNetworks.Select(network =>
                    new SellerSocialNetworkDto
                    {
                        Name = network.Name.ToString(),
                        Url = network.Url
                    }).ToList(),
                new RatingSummaryDto(
                    sellerProfile.RatingCount == 0 ? null : sellerProfile.RatingAverage,
                    sellerProfile.RatingCount));
}
