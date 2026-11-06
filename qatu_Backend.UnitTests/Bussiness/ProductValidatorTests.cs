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
    public void ValidateForUpdate_WhenStockIsLessThanOne_ThrowsWithStockField()
    {
        var product = new Product
        {
            Name = "Updated product",
            StockQuantity = 0
        };

        var exception = Assert.Throws<IncompleteProductException>(
            () => ProductValidator.ValidateForUpdate(product, priceWasProvided: false));

        Assert.Contains(exception.Details, detail => detail.Field == "stockQuantity");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(0.99)]
    [InlineData(2000.01)]
    public void ValidateForUpdate_WhenProvidedPriceIsOutOfRange_ThrowsWithPriceField(decimal price)
    {
        var product = new Product
        {
            Name = "Updated product",
            Price = price,
            StockQuantity = 1
        };

        var exception = Assert.Throws<IncompleteProductException>(
            () => ProductValidator.ValidateForUpdate(product, priceWasProvided: true));

        Assert.Contains(exception.Details, detail => detail.Field == "price");
    }

    [Fact]
    public void ValidateForUpdate_WhenDescriptionExceeds1000Characters_ThrowsWithDescriptionField()
    {
        var product = new Product
        {
            Name = "Updated product",
            Description = new string('a', 1001),
            StockQuantity = 1
        };

        var exception = Assert.Throws<IncompleteProductException>(
            () => ProductValidator.ValidateForUpdate(product, priceWasProvided: false));

        Assert.Contains(exception.Details, detail => detail.Field == "description");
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
            Images = new List<ProductImage> { new() { Url = "https://example.com/image.jpg", DisplayOrder = 1 } }
        };

        ProductValidator.ValidateForPublish(product);
    }

    [Theory]
    [InlineData(0.99)]
    [InlineData(2000.01)]
    public void ValidateForPublish_WhenPriceIsOutOfRange_ThrowsWithPriceField(decimal price)
    {
        var product = new Product
        {
            Name = "Published product",
            Description = "Product description",
            Price = price,
            StockQuantity = 1,
            Seller = new SellerProfile { UserId = Guid.NewGuid(), Status = SellerStatus.Approved },
            Categories = new List<Category> { new() { CategoryId = 1, Name = "Category" } },
            Images = new List<ProductImage> { new() { Url = "https://example.com/image.jpg", DisplayOrder = 1 } }
        };

        var exception = Assert.Throws<IncompleteProductException>(
            () => ProductValidator.ValidateForPublish(product));

        Assert.Contains(exception.Details, detail => detail.Field == "price");
    }

    [Fact]
    public void ValidateForPublish_WhenMoreThanThreeCategories_ThrowsWithCategoriesField()
    {
        var product = new Product
        {
            Name = "Published product",
            Description = "Product description",
            Price = 100,
            StockQuantity = 1,
            Seller = new SellerProfile { UserId = Guid.NewGuid(), Status = SellerStatus.Approved },
            Categories = new List<Category>
            {
                new() { CategoryId = 1, Name = "Cat 1" },
                new() { CategoryId = 2, Name = "Cat 2" },
                new() { CategoryId = 3, Name = "Cat 3" },
                new() { CategoryId = 4, Name = "Cat 4" }
            },
            Images = new List<ProductImage> { new() { Url = "https://example.com/image.jpg", DisplayOrder = 1 } }
        };

        var exception = Assert.Throws<IncompleteProductException>(
            () => ProductValidator.ValidateForPublish(product));

        Assert.Contains(exception.Details, detail => detail.Field == "categories");
    }

    [Fact]
    public void ValidateForPublish_WhenImageDisplayOrdersAreDuplicated_ThrowsWithImagesField()
    {
        var product = new Product
        {
            Name = "Published product",
            Description = "Product description",
            Price = 100,
            StockQuantity = 1,
            Seller = new SellerProfile { UserId = Guid.NewGuid(), Status = SellerStatus.Approved },
            Categories = new List<Category> { new() { CategoryId = 1, Name = "Cat 1" } },
            Images = new List<ProductImage>
            {
                new() { Url = "https://example.com/image1.jpg", DisplayOrder = 1 },
                new() { Url = "https://example.com/image2.jpg", DisplayOrder = 1 }
            }
        };

        var exception = Assert.Throws<IncompleteProductException>(
            () => ProductValidator.ValidateForPublish(product));

        Assert.Contains(exception.Details, detail => detail.Field == "images");
    }

    [Fact]
    public void ValidateForPublish_WhenDescriptionExceeds1000Characters_ThrowsWithDescriptionField()
    {
        var product = new Product
        {
            Name = "Published product",
            Description = new string('a', 1001),
            Price = 100,
            StockQuantity = 1,
            Seller = new SellerProfile { UserId = Guid.NewGuid(), Status = SellerStatus.Approved },
            Categories = new List<Category> { new() { CategoryId = 1, Name = "Cat 1" } },
            Images = new List<ProductImage> { new() { Url = "https://example.com/image.jpg", DisplayOrder = 1 } }
        };

        var exception = Assert.Throws<IncompleteProductException>(
            () => ProductValidator.ValidateForPublish(product));

        Assert.Contains(exception.Details, detail => detail.Field == "description");
    }

    [Theory]
    [InlineData(ProductStatus.Archived)]
    [InlineData(ProductStatus.Withdrawn)]
    public void ValidatePublishedStatusTransition_WhenTransitioningToArchivedOrWithdrawn_DoesNotThrow(ProductStatus newStatus)
    {
        ProductValidator.ValidatePublishedStatusTransition(ProductStatus.Published, newStatus);
    }

    [Theory]
    [InlineData(ProductStatus.Draft)]
    [InlineData(ProductStatus.Published)]
    public void ValidatePublishedStatusTransition_WhenPublishedTransitionsToInvalidStatus_Throws(ProductStatus newStatus)
    {
        var exception = Assert.Throws<IncompleteProductException>(
            () => ProductValidator.ValidatePublishedStatusTransition(ProductStatus.Published, newStatus));

        Assert.Contains(exception.Details, detail => detail.Field == "status");
    }

    [Theory]
    [InlineData(ProductStatus.Draft)]
    [InlineData(ProductStatus.Published)]
    [InlineData(ProductStatus.Archived)]
    [InlineData(ProductStatus.Withdrawn)]
    public void ValidatePublishedStatusTransition_WhenTransitioningFromDraft_DoesNotThrow(ProductStatus newStatus)
    {
        ProductValidator.ValidatePublishedStatusTransition(ProductStatus.Draft, newStatus);
    }
}