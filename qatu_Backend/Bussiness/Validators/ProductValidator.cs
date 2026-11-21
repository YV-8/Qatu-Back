using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Services;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Bussiness.Validators;

public static class ProductValidator
{
    private const int MinNameLength = 2;
    private const int MaxDescriptionLength = 1000;
    private const int MaxImages = 5;
    private const int MinCategories = 1;
    private const int MaxCategories = 3;
    private const decimal MinPrice = 1m;
    private const decimal MaxPrice = 2000m;

    /// Mínimo para guardar un borrador: identificable en el panel y sin valores absurdos.
    public static void ValidateForDraft(Product product)
    {
        var errors = new List<ValidationErrorDetailDto>();

        CheckName(product, errors);
        CheckCurrency(product, errors);
        CheckMaxDescription(product, errors);
        CheckImages(product, errors);
        CheckMaxCategories(product, errors);
        CheckStock(product, errors);

        if (product.Price < 0 || (product.Price > 0 && product.Price < MinPrice) || product.Price > MaxPrice)
        {
            errors.Add(new("price", $"Price must be between {MinPrice} and {MaxPrice}."));
        }

        ThrowIfAny(errors);
    }

    public static void ValidateForUpdate(Product product, bool priceWasProvided)
    {
        var errors = new List<ValidationErrorDetailDto>();

        if (product.StockQuantity < 1)
        {
            errors.Add(new("stockQuantity", "Stock quantity must be at least 1."));
        }

        CheckCurrency(product, errors);

        if ((priceWasProvided || product.Price != 0)
            && (product.Price < MinPrice || product.Price > MaxPrice))
        {
            errors.Add(new("price", $"Price must be between {MinPrice} and {MaxPrice}."));
        }

        CheckMaxDescription(product, errors);
        CheckImages(product, errors);
        CheckMaxCategories(product, errors);

        ThrowIfAny(errors);
    }

    /// <summary>
    /// Validates status transitions for published products.
    /// If a product is published, it can only transition to Archived or Withdrawn.
    /// </summary>
    public static void ValidatePublishedStatusTransition(ProductStatus currentStatus, ProductStatus newStatus)
    {
        var errors = new List<ValidationErrorDetailDto>();

        if (currentStatus == ProductStatus.Published)
        {
            if (newStatus != ProductStatus.Archived && newStatus != ProductStatus.Withdrawn)
            {
                errors.Add(new("status", 
                    "A published product can only be transitioned to Archived or Withdrawn status."));
            }
        }

        ThrowIfAny(errors);
    }

    /// Todo lo necesario para que un comprador lo vea.
    public static void ValidateForPublish(Product product)
    {
        var errors = new List<ValidationErrorDetailDto>();

        if (product.Images is null || product.Images.Count == 0)
        {
            errors.Add(new("images", "At least one product image is required."));
        }
        else
        {
            CheckImages(product, errors);
        }

        CheckName(product, errors);
        CheckCurrency(product, errors);
        CheckMinimumStock(product, errors);

        if (product.Price < MinPrice || product.Price > MaxPrice)
        {
            errors.Add(new("price", $"Price must be between {MinPrice} and {MaxPrice}."));
        }

        if (product.Categories is null || product.Categories.Count < MinCategories)
        {
            errors.Add(new("categories", "At least one category is required."));
        }
        else
        {
            CheckMaxCategories(product, errors);
        }

        if (string.IsNullOrWhiteSpace(product.Description))
        {
            errors.Add(new("description", "Product description is required."));
        }
        else
        {
            CheckMaxDescription(product, errors);
        }

        if (product.Seller is not null && product.Seller.Status != SellerStatus.Approved)
        {
            errors.Add(new("seller", "Seller must be active and approved to publish products."));
        }

        ThrowIfAny(errors);
    }

    // ── reglas compartidas ──

    private static void CheckName(Product product, List<ValidationErrorDetailDto> errors)
    {
        if (string.IsNullOrWhiteSpace(product.Name) || product.Name.Trim().Length < MinNameLength)
        {
            errors.Add(new("name", $"Product name is required and must have at least {MinNameLength} characters."));
        }
    }

    private static void CheckCurrency(Product product, List<ValidationErrorDetailDto> errors)
    {
        if (product.Currency.Length != 3 || product.Currency.Any(character => !char.IsAsciiLetterUpper(character)))
        {
            errors.Add(new("currency", "Currency must be a three-letter ISO code, such as USD."));
        }
    }

    private static void CheckMaxDescription(Product product, List<ValidationErrorDetailDto> errors)
    {
        if (product.Description is { Length: > MaxDescriptionLength })
        {
            errors.Add(new("description", $"Product description cannot exceed {MaxDescriptionLength} characters."));
        }
    }

    private static void CheckImages(Product product, List<ValidationErrorDetailDto> errors)
    {
        if (product.Images is null || product.Images.Count == 0)
        {
            return;
        }

        if (product.Images.Count > MaxImages)
        {
            errors.Add(new("images", $"A maximum of {MaxImages} product images are allowed."));
        }

        if (product.Images.Any(image => image.DisplayOrder < 1))
        {
            errors.Add(new("images", "Image displayOrder must be greater than or equal to 1."));
        }

        if (product.Images.Select(image => image.DisplayOrder).Distinct().Count() != product.Images.Count)
        {
            errors.Add(new("images", "Image displayOrder values must be unique."));
        }
    }

    private static void CheckMaxCategories(Product product, List<ValidationErrorDetailDto> errors)
    {
        if (product.Categories is { Count: > MaxCategories })
        {
            errors.Add(new("categories", $"A maximum of {MaxCategories} categories are allowed."));
        }
    }

    private static void CheckStock(Product product, List<ValidationErrorDetailDto> errors)
    {
        if (product.StockQuantity < 0)
        {
            errors.Add(new("stockQuantity", "Stock quantity cannot be negative."));
        }
    }

    private static void CheckMinimumStock(Product product, List<ValidationErrorDetailDto> errors)
    {
        if (product.StockQuantity < 1)
        {
            errors.Add(new("stockQuantity", "Stock quantity must be at least 1."));
        }
    }

    private static void ThrowIfAny(List<ValidationErrorDetailDto> errors)
    {
        if (errors.Count > 0)
        {
            throw new IncompleteProductException(errors);
        }
    }
}