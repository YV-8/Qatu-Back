using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Domain.Entities;

public class SellerRequestSocialNetwork
{
    public int SellerRequestSocialNetworkId { get; set; }
    public int SellerRequestId { get; set; }
    public SellerRequest SellerRequest { get; set; } = null!;
    public SocialNetworkName Name { get; set; }
    public required string Url { get; set; }
}
