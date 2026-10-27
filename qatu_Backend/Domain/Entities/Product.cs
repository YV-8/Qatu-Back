namespace qatu_Backend.Domain.Entities;

using qatu_Backend.Domain.Enums;

public class Product
{
    public int ProductId { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public int StockQuantity { get; set; }
    public string AdditionalInfoJson { get; set; } = "{}";

    public Guid SellerId { get; set; }
    public SellerProfile Seller { get; set; } = null!;

    public ProductStatus Status { get; set; } = ProductStatus.Draft;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    public ICollection<Category> Categories { get; set; } = new List<Category>();
    public ICollection<ProductImage> Images { get; set; } = new List<ProductImage>();
    public ICollection<ProductRating> Ratings { get; set; } = new List<ProductRating>();
}
