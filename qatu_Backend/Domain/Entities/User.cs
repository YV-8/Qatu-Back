using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Domain.Entities;

public class User
{
    public Guid UserId { get; set; }
    public required string ExternalIdentityId { get; set; }
    public required string DisplayName { get; set; }
    public string? PhoneNumber { get; set; }
    public string? AvatarUrl { get; set; }
    public UserRole Role { get; set; } = UserRole.Buyer;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public SellerProfile? SellerProfile { get; set; }
    public ICollection<ProductRating> ProductRatings { get; set; }
        = new List<ProductRating>();
    public ICollection<SellerRequest> SellerRequests { get; set; }
        = new List<SellerRequest>();
    public ICollection<Order> Orders { get; set; }
        = new List<Order>();
}
