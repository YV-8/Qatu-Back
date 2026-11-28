using Microsoft.EntityFrameworkCore;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;
using qatu_Backend.Domain.Interfaces;

namespace qatu_Backend.DataAccess.Repositories;

public sealed class PublicSellerRepository(ApplicationDbContext context) : IPublicSellerRepository
{
    public Task<SellerProfile?> GetApprovedAsync(
        Guid sellerId,
        CancellationToken cancellationToken = default) =>
        context.SellerProfiles
            .AsNoTracking()
            .Include(seller => seller.User)
            .FirstOrDefaultAsync(
                seller => seller.SellerId == sellerId && seller.Status == SellerStatus.Approved,
                cancellationToken);
}
