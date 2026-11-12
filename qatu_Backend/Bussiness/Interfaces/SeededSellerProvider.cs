using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.Bussiness.Services;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.DataAccess.Seeding;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Api.Security;

public sealed class SeededSellerProvider(
    IHttpContextAccessor? httpContextAccessor = null,
    ApplicationDbContext? db = null) : ICurrentSellerProvider
{
    public Guid GetSellerId()
    {
        var principal = httpContextAccessor?.HttpContext?.User;
        if (principal?.Identity?.IsAuthenticated == true && db is not null)
        {
            var uidClaim = principal.FindFirstValue("qatu_uid");
            if (Guid.TryParse(uidClaim, out var userId))
            {
                var seller = db.SellerProfiles
                    .AsNoTracking()
                    .FirstOrDefault(s => s.UserId == userId);

                if (seller is null || seller.Status != SellerStatus.Approved)
                {
                    throw new SellerUnavailableException(
                        "SELLER_NOT_APPROVED",
                        "The authenticated user does not have an approved seller profile.");
                }

                return seller.SellerId;
            }

            var sub = principal.FindFirstValue("sub");
            if (!string.IsNullOrWhiteSpace(sub))
            {
                var seller = db.SellerProfiles
                    .AsNoTracking()
                    .Include(s => s.User)
                    .FirstOrDefault(s => s.User.ExternalIdentityId == sub);

                if (seller is null || seller.Status != SellerStatus.Approved)
                {
                    throw new SellerUnavailableException(
                        "SELLER_NOT_APPROVED",
                        "The authenticated user does not have an approved seller profile.");
                }

                return seller.SellerId;
            }
        }

        return DatabaseSeeder.SellerProfileId;
    }
}
