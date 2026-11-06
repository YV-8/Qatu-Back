using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Services;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;
using qatu_Backend.Domain.Interfaces;
using qatu_Backend.Domain.Models;

namespace qatu_Backend.UnitTests.Bussiness;

public sealed class SellerDashboardServiceTests
{
    private static readonly Guid SellerId =
        Guid.Parse("20000000-0000-0000-0000-0000000000aa");

    [Fact]
    public async Task GetAsync_AsksTheRepositoryForTheApprovedWorkspaceOfTheCaller()
    {
        var repository = new FakeSellerDashboardRepository
        {
            Snapshot = new SellerDashboardSnapshot
            {
                SellerId = SellerId,
                StoreName = "Artesanías Qatu",
                SellerStatus = SellerStatus.Approved,
                CountsByStatus = new Dictionary<ProductStatus, int>(),
                LowStock = Array.Empty<SellerStockItem>(),
                OutOfStock = Array.Empty<SellerStockItem>()
            }
        };
        var service = new SellerDashboardService(repository);

        await service.GetAsync("iam-seller-1");

        Assert.Equal("iam-seller-1", repository.ReceivedExternalIdentityId);
        Assert.Equal(5, repository.ReceivedLowStockThreshold);
    }

    [Fact]
    public async Task GetAsync_MapsStoreCountsAndStockAlerts()
    {
        var repository = new FakeSellerDashboardRepository
        {
            Snapshot = new SellerDashboardSnapshot
            {
                SellerId = SellerId,
                StoreName = "Artesanías Qatu",
                SellerStatus = SellerStatus.Approved,
                CountsByStatus = new Dictionary<ProductStatus, int>
                {
                    [ProductStatus.Draft] = 2,
                    [ProductStatus.Published] = 9,
                    [ProductStatus.Archived] = 3,
                    [ProductStatus.Withdrawn] = 1
                },
                LowStock =
                [
                    new SellerStockItem
                    {
                        ProductId = 6,
                        Name = "Charango",
                        StockQuantity = 5
                    }
                ],
                OutOfStock =
                [
                    new SellerStockItem
                    {
                        ProductId = 11,
                        Name = "Poncho Tarabuco",
                        StockQuantity = 0
                    }
                ]
            }
        };
        var service = new SellerDashboardService(repository);

        var dashboard = await service.GetAsync("iam-seller-1");

        Assert.Equal(SellerId, dashboard.Store.Id);
        Assert.Equal("Artesanías Qatu", dashboard.Store.Name);
        Assert.Equal(2, dashboard.ProductCounts.Draft);
        Assert.Equal(9, dashboard.ProductCounts.Published);
        Assert.Equal(1, dashboard.ProductCounts.Withdrawn);
        Assert.Equal(
            new[] { "Charango" },
            dashboard.LowStock.Select(product => product.Name));
        Assert.Equal(5, Assert.Single(dashboard.LowStock).Quantity);
        Assert.Equal(6, Assert.Single(dashboard.LowStock).Id);
        Assert.Equal(11, Assert.Single(dashboard.OutOfStock).Id);
        Assert.Equal("Poncho Tarabuco", Assert.Single(dashboard.OutOfStock).Name);
    }

    [Fact]
    public async Task GetAsync_ReportsArchivedProductsAsUnpublished()
    {
        var repository = new FakeSellerDashboardRepository
        {
            Snapshot = new SellerDashboardSnapshot
            {
                SellerId = SellerId,
                StoreName = "Artesanías Qatu",
                SellerStatus = SellerStatus.Approved,
                CountsByStatus = new Dictionary<ProductStatus, int>
                {
                    [ProductStatus.Archived] = 4
                },
                LowStock = Array.Empty<SellerStockItem>(),
                OutOfStock = Array.Empty<SellerStockItem>()
            }
        };
        var service = new SellerDashboardService(repository);

        var dashboard = await service.GetAsync("iam-seller-1");

        Assert.Equal(4, dashboard.ProductCounts.Unpublished);
        Assert.Equal(0, dashboard.ProductCounts.Draft);
        Assert.Equal(0, dashboard.ProductCounts.Published);
        Assert.Equal(0, dashboard.ProductCounts.Withdrawn);
    }

    [Fact]
    public async Task GetAsync_WhenCallerHasNoWorkspace_DeniesAccess()
    {
        var repository = new FakeSellerDashboardRepository();
        var service = new SellerDashboardService(repository);

        var exception = await Assert.ThrowsAsync<SellerWorkspaceDeniedException>(() =>
            service.GetAsync("iam-buyer-1"));

        Assert.Equal("SELLER_WORKSPACE_NOT_FOUND", exception.Code);
    }

    [Theory]
    [InlineData(SellerStatus.Pending, "SELLER_NOT_APPROVED")]
    [InlineData(SellerStatus.Rejected, "SELLER_NOT_APPROVED")]
    [InlineData(SellerStatus.Suspended, "SELLER_NOT_APPROVED")]
    public async Task GetAsync_WhenWorkspaceIsNotApproved_DeniesAccess(
        SellerStatus status,
        string expectedCode)
    {
        var repository = new FakeSellerDashboardRepository
        {
            Snapshot = new SellerDashboardSnapshot
            {
                SellerId = SellerId,
                StoreName = "Artesanías Qatu",
                SellerStatus = status,
                CountsByStatus = new Dictionary<ProductStatus, int>(),
                LowStock = Array.Empty<SellerStockItem>(),
                OutOfStock = Array.Empty<SellerStockItem>()
            }
        };
        var service = new SellerDashboardService(repository);

        var exception = await Assert.ThrowsAsync<SellerWorkspaceDeniedException>(() =>
            service.GetAsync("iam-seller-1"));

        Assert.Equal(expectedCode, exception.Code);
    }

    private sealed class FakeSellerDashboardRepository : IProductRepository
    {
        public SellerDashboardSnapshot? Snapshot { get; init; }

        public string? ReceivedExternalIdentityId { get; private set; }
        public int? ReceivedLowStockThreshold { get; private set; }

        public IQueryable<Product> GetPublishedProducts() =>
            throw new NotSupportedException();

        public Task<SellerDashboardSnapshot?> GetDashboardByUserAsync(
            string externalIdentityId,
            int lowStockThreshold,
            CancellationToken cancellationToken = default)
        {
            ReceivedExternalIdentityId = externalIdentityId;
            ReceivedLowStockThreshold = lowStockThreshold;
            return Task.FromResult(Snapshot);
        }

        public Task<(IReadOnlyCollection<ProductListItem> Items, int TotalCount)>
            GetPagedAsync(
                int page,
                int pageSize,
                int? categoryId,
                string? searchTerm,
                ProductStatus status,
                decimal? minPrice = null,
                decimal? maxPrice = null,
                Guid? sellerId = null,
                ProductSort sort = ProductSort.Newest,
                CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> CategoryExistsAsync(
            int categoryId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Product?> GetDetailsAsync(
            int productId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyCollection<Product>> GetBySellerAsync(
            Guid sellerId,
            ProductStatus? status = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<SellerProfile?> GetApprovedSellerAsync(
            Guid sellerId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Product?> GetByIdDetailsSellerAsync(
            int id,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyCollection<Category>> GetOrCreateCategoriesAsync(
            IReadOnlyCollection<int>? categoryIds,
            IReadOnlyCollection<string>? categoryNames,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<SellerProfile?> GetDefaultApprovedSellerAsync(
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Product> CreateProductAsync(
            Product product,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<(IReadOnlyCollection<Product> Items, int TotalCount)>
            GetByCategoryAsync(
                int categoryId,
                int page,
                int pageSize,
                CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Product?> GetByIdAsync(
            int id,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> ExistsAsync(
            int id,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Product> AddAsync(
            Product entity,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task Update(Product entity) => throw new NotSupportedException();

        public Task Remove(Product entity) => throw new NotSupportedException();
    }
}
