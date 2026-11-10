namespace qatu_Backend.Domain.Entities;

public class ProductRating
{
    public int ProductRatingId { get; set; }
    public int Rating { get; set; }
    public string? Comment { get; set; }
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}
