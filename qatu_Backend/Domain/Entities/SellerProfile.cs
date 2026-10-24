using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Domain.Entities;

public class SellerProfile
{
    public Guid SellerId { get; set; }

    public required Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public string? Description { get; set; }
    public SellerStatus Status { get; set; } = SellerStatus.Pending;

    public ICollection<Product> Products { get; set; } = new List<Product>();
}

