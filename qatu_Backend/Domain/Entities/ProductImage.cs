namespace qatu_Backend.Domain.Entities;

public class ProductImage
{
    public Guid ProductImageId { get; set; }
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;

    public required string Url { get; set; }
    public string? AltText { get; set; }
    public int DisplayOrder { get; set; }
    public bool IsPrimary { get; set; }
}
