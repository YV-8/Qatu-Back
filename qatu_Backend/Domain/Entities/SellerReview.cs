namespace qatu_Backend.Domain.Entities;

/// <summary>
/// Review a buyer leaves for a seller after an order. Uniqueness is enforced
/// per (order, seller): an order can contain items from several sellers.
/// </summary>
public class SellerReview
{
    public int SellerReviewId { get; set; }
    public int Rating { get; set; }
    public string? Comment { get; set; }

    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;

    public Guid SellerId { get; set; }
    public SellerProfile Seller { get; set; } = null!;

    public Guid BuyerId { get; set; }
    public User Buyer { get; set; } = null!;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}
