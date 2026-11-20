using Microsoft.EntityFrameworkCore;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Entities;

namespace qatu_Backend.UnitTests.DataAccess;

public sealed class RatingsSchemaTests
{
    [Fact]
    public void ProductRating_HasUniqueOrderItemIndexAndNoUserProductUniqueIndex()
    {
        using var database = CreateContext();
        var entity = database.Model.FindEntityType(typeof(ProductRating));
        Assert.NotNull(entity);

        var orderItemIndex = Assert.Single(
            entity.GetIndexes(),
            index => index.Properties.Count == 1
                && index.Properties[0].Name == nameof(ProductRating.OrderItemId));

        Assert.True(orderItemIndex.IsUnique);
        Assert.Equal("\"OrderItemId\" IS NOT NULL", orderItemIndex.GetFilter());

        var userProductIndex = Assert.Single(
            entity.GetIndexes(),
            index => index.Properties.Select(property => property.Name)
                .SequenceEqual([nameof(ProductRating.UserId), nameof(ProductRating.ProductId)]));

        Assert.False(userProductIndex.IsUnique);
    }

    [Fact]
    public void SellerReview_HasUniqueOrderAndSellerIndex()
    {
        using var database = CreateContext();
        var entity = database.Model.FindEntityType(typeof(SellerReview));
        Assert.NotNull(entity);

        var index = Assert.Single(
            entity.GetIndexes(),
            candidate => candidate.Properties.Select(property => property.Name)
                .SequenceEqual([nameof(SellerReview.OrderId), nameof(SellerReview.SellerId)]));

        Assert.True(index.IsUnique);
    }

    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"ratings-schema-{Guid.NewGuid()}")
            .Options;

        return new ApplicationDbContext(options);
    }
}
