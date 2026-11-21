using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Domain.Entities;

public class SellerProfile
{
    public Guid SellerId { get; set; }

    public required Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public string Title { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string? Description { get; set; }
    public SellerStatus Status { get; set; } = SellerStatus.Pending;
    public double? RatingAverage { get; set; }
    public int RatingCount { get; set; }

    public ICollection<Product> Products { get; set; } = new List<Product>();
    public ICollection<SellerSocialNetwork> SocialNetworks { get; set; }
        = new List<SellerSocialNetwork>();
}

