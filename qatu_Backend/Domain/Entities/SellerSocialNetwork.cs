using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Domain.Entities;

public class SellerSocialNetwork
{
    public int SellerSocialNetworkId { get; set; }
    public Guid SellerId { get; set; }
    public SellerProfile Seller { get; set; } = null!;
    public SocialNetworkName Name { get; set; }
    public required string Url { get; set; }
}
