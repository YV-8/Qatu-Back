using qatu_Backend.Bussiness.Services;
using qatu_Backend.Bussiness.Validators;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.UnitTests.Bussiness;

public sealed class ProductValidatorTests
{
    [Fact]
    public void ValidateForDraft_WhenMinimumFieldsAreValid_DoesNotThrow()
    {
        var product = new Product
        {
            Name = "Draft product",
            StockQuantity = 0
        };

        ProductValidator.ValidateForDraft(product);
    }

    [Theory]
    [InlineData(" ", "name")]
    [InlineData("A", "name")]
    public void ValidateForDraft_WhenNameIsInvalid_ThrowsWithField(string name, string field)
    {
        var product = new Product
        {
            Name = name,
            StockQuantity = 1
        };

        var exception = Assert.Throws<IncompleteProductException>(
            () => ProductValidator.ValidateForDraft(product));

        Assert.Contains(exception.Details, detail => detail.Field == field);
    }

    [Fact]
    public void ValidateForDraft_WhenPriceIsNegative_ThrowsWithPriceField()
    {
        var product = new Product
        {
            Name = "Draft product",
            Price = -1,
            StockQuantity = 1
        };

        var exception = Assert.Throws<IncompleteProductException>(
            () => ProductValidator.ValidateForDraft(product));

        Assert.Contains(exception.Details, detail => detail.Field == "price");
    }

    [Fact]
    public void ValidateForPublish_WhenRequiredDataIsMissing_ReportsAllMissingFields()
    {
        var product = new Product
        {
            Name = "Published product",
            Price = 0,
            StockQuantity = 1,
            Seller = new SellerProfile { UserId = Guid.NewGuid(), Status = SellerStatus.Approved }
        };

        var exception = Assert.Throws<IncompleteProductException>(
            () => ProductValidator.ValidateForPublish(product));

        Assert.Contains(exception.Details, detail => detail.Field == "images");
        Assert.Contains(exception.Details, detail => detail.Field == "price");
        Assert.Contains(exception.Details, detail => detail.Field == "categories");
        Assert.Contains(exception.Details, detail => detail.Field == "description");
    }

    [Fact]
    public void ValidateForPublish_WhenProductIsComplete_DoesNotThrow()
    {
        var product = new Product
        {
            Name = "Published product",
            Description = "Product description",
            Price = 10,
            StockQuantity = 1,
            Seller = new SellerProfile { UserId = Guid.NewGuid(), Status = SellerStatus.Approved },
            Categories = new List<Category> { new() { CategoryId = 1, Name = "Category" } },
            Images = new List<ProductImage> { new() { Url = "https://example.com/image.jpg" } }
        };

        ProductValidator.ValidateForPublish(product);
    }
}