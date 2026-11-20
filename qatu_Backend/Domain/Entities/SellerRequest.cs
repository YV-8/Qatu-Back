using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Domain.Entities;

public class SellerRequest
{
    public int SellerRequestId { get; set; }
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public string Title { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public required string Description { get; set; }
    public SellerRequestStatus Status { get; set; } = SellerRequestStatus.Pending;
    public Guid? ReviewedByUserId { get; set; }
    public User? ReviewedByUser { get; set; }
    public string? ReviewNote { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReviewedAt { get; set; }
    public ICollection<SellerRequestSocialNetwork> SocialNetworks { get; set; }
        = new List<SellerRequestSocialNetwork>();
}

