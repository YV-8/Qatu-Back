using Microsoft.EntityFrameworkCore;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.Bussiness.Services;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.UnitTests.DataAccess;

public sealed class ProductUpdatePersistenceTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UpdateProductInfo_PersistsNewAndReplacementImages(bool hasExistingImages)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        using var context = new ApplicationDbContext(options);
        var sellerId = Guid.NewGuid();
        var user = new User
        {
            UserId = Guid.NewGuid(),
            ExternalIdentityId = "test-update",
            DisplayName = "Seller"
        };
        var seller = new SellerProfile
        {
            SellerId = sellerId,
            UserId = user.UserId,
            User = user,
            Status = SellerStatus.Approved
        };
        var product = new Product
        {
            ProductId = 15,
            Name = "pan",
            Price = 30.5m,
            StockQuantity = 1,
            Seller = seller,
            SellerId = sellerId,
            Status = ProductStatus.Draft
        };
        if (hasExistingImages)
        {
            product.Images.Add(new ProductImage { Url = "old.jpg", DisplayOrder = 1 });
            product.Images.Add(new ProductImage { Url = "removed.jpg", DisplayOrder = 3 });
        }
        context.Products.Add(product);
        context.Categories.Add(new Category { CategoryId = 4, Name = "Food" });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var service = new ProductService(new ProductRepository(context), new TestSellerProvider(sellerId));
        await service.UpdateProductInfoAsync(15, new UpdateProductInfoRequestDto
        {
            Description = "Pan artesanal",
            Currency = "eur",
            CategoryIds = new[] { 4 },
            Images = new[]
            {
                new ProductImageInputDto { Url = "https://example.org/pan.jpg", DisplayOrder = 1 },
                new ProductImageInputDto { Url = "https://example.org/pan2.jpg", DisplayOrder = 2 }
            }
        });

        context.ChangeTracker.Clear();
        var saved = await context.Products.Include(p => p.Images).Include(p => p.Categories)
            .SingleAsync(p => p.ProductId == 15);
        Assert.Equal(ProductStatus.Published, saved.Status);
        Assert.Equal("EUR", saved.Currency);
        Assert.Equal(4, Assert.Single(saved.Categories).CategoryId);
        Assert.Equal(new[] { "https://example.org/pan.jpg", "https://example.org/pan2.jpg" },
            saved.Images.OrderBy(i => i.DisplayOrder).Select(i => i.Url));
        Assert.Equal(2, await context.ProductImages.CountAsync());
    }

    private sealed class TestSellerProvider(Guid sellerId) : ICurrentSellerProvider
    {
        public Guid GetSellerId() => sellerId;
    }
}
