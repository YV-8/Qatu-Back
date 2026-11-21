using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Domain.Entities;

public class Order
{
    public int OrderId { get; set; }
    public Guid BuyerId { get; set; }
    public User Buyer { get; set; } = null!;
    public OrderStatus Status { get; set; } = OrderStatus.Pending;
    public decimal TotalAmount { get; set; }
    public string Currency { get; set; } = "USD";
    public string? IdempotencyKey { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();
}

