using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.Domain.Enums;
using qatu_Backend.Domain.Interfaces;

namespace qatu_Backend.Bussiness.Services;

public sealed class SellerDashboardService : ISellerDashboardService
{
    public const int LowStockThreshold = 5;

    private readonly IProductRepository _productRepository;

    public SellerDashboardService(IProductRepository productRepository)
    {
        _productRepository = productRepository;
    }

    public async Task<SellerDashboardDto> GetAsync(
        string externalIdentityId,
        CancellationToken cancellationToken = default)
    {
        var snapshot = await _productRepository.GetDashboardByUserAsync(
            externalIdentityId,
            LowStockThreshold,
            cancellationToken);

        if (snapshot is null)
        {
            throw new SellerWorkspaceDeniedException(
                "SELLER_WORKSPACE_NOT_FOUND",
                "The authenticated account does not own a seller workspace.");
        }

        if (snapshot.SellerStatus != SellerStatus.Approved)
        {
            throw new SellerWorkspaceDeniedException(
                "SELLER_NOT_APPROVED",
                $"The seller workspace is {snapshot.SellerStatus.ToString().ToLowerInvariant()}.");
        }

        return new SellerDashboardDto
        {
            Store = new StoreSummaryDto
            {
                Id = snapshot.SellerId,
                Name = snapshot.StoreName
            },
            ProductCounts = new ProductCountsDto
            {
                Draft = CountOf(snapshot.CountsByStatus, ProductStatus.Draft),
                Published = CountOf(snapshot.CountsByStatus, ProductStatus.Published),
                Unpublished = CountOf(snapshot.CountsByStatus, ProductStatus.Archived),
                Withdrawn = CountOf(snapshot.CountsByStatus, ProductStatus.Withdrawn)
            },
            LowStock = snapshot.LowStock
                .Select(product => new LowStockProductDto
                {
                    Id = product.ProductId,
                    Name = product.Name,
                    Quantity = product.StockQuantity
                })
                .ToList(),
            OutOfStock = snapshot.OutOfStock
                .Select(product => new OutOfStockProductDto
                {
                    Id = product.ProductId,
                    Name = product.Name
                })
                .ToList()
        };
    }

    private static int CountOf(
        IReadOnlyDictionary<ProductStatus, int> counts,
        ProductStatus status)
        => counts.TryGetValue(status, out var count) ? count : 0;
}
