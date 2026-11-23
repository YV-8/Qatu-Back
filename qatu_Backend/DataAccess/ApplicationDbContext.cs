using Microsoft.EntityFrameworkCore;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.DataAccess.Repositories;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Category> Categories { get; set; }
    public DbSet<Product> Products { get; set; }
    public DbSet<ProductImage> ProductImages { get; set; }
    public DbSet<ProductRating> ProductRatings { get; set; }
    public DbSet<User> Users { get; set; }
    public DbSet<SellerProfile> SellerProfiles { get; set; }
    public DbSet<SellerSocialNetwork> SellerSocialNetworks { get; set; }
    public DbSet<SellerRequest> SellerRequests { get; set; }
    public DbSet<SellerRequestSocialNetwork> SellerRequestSocialNetworks { get; set; }
    public DbSet<Order> Orders { get; set; }
    public DbSet<OrderItem> OrderItems { get; set; }
    public DbSet<SellerReview> SellerReviews { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Category>(entity =>
        {
            entity.ToTable("Categories");
            entity.HasKey(e => e.CategoryId);

            entity.Property(e => e.Name)
                .IsRequired()
                .HasMaxLength(100);

            entity.HasIndex(e => e.Name)
                .IsUnique();
        });

        modelBuilder.Entity<Product>(entity =>
        {
            entity.ToTable("Products", table =>
                table.HasCheckConstraint("CK_Products_Currency_USD", "\"Currency\" = 'USD'"));
            entity.HasKey(e => e.ProductId);

            entity.Property(e => e.Name)
                .IsRequired()
                .HasMaxLength(150);

            entity.Property(e => e.Description)
                .HasMaxLength(1000);

            entity.Property(e => e.Price)
                .HasPrecision(12, 2);

            entity.Property(e => e.Currency)
                .HasMaxLength(3)
                .HasDefaultValue("USD")
                .IsRequired();

            entity.Property(e => e.Status)
                .HasConversion<string>()
                .HasMaxLength(20);

            entity.HasOne(e => e.Seller)
                .WithMany(e => e.Products)
                .HasForeignKey(e => e.SellerId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasMany(e => e.Categories)
                .WithMany(e => e.Products)
                .UsingEntity<Dictionary<string, object>>(
                    "ProductCategory",
                    right => right
                        .HasOne<Category>()
                        .WithMany()
                        .HasForeignKey("CategoryId")
                        .OnDelete(DeleteBehavior.Cascade),
                    left => left
                        .HasOne<Product>()
                        .WithMany()
                        .HasForeignKey("ProductId")
                        .OnDelete(DeleteBehavior.Cascade),
                    join =>
                    {
                        join.ToTable("ProductCategories");
                        join.HasKey("ProductId", "CategoryId");
                    });
        });

        modelBuilder.Entity<ProductImage>(entity =>
        {
            entity.ToTable("ProductImages");
            entity.HasKey(e => e.ProductImageId);

            entity.Property(e => e.Url)
                .IsRequired()
                .HasMaxLength(2048);

            entity.HasOne(e => e.Product)
                .WithMany(e => e.Images)
                .HasForeignKey(e => e.ProductId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(e => new { e.ProductId, e.DisplayOrder })
                .IsUnique();
        });

        modelBuilder.Entity<ProductRating>(entity =>
        {
            entity.ToTable("ProductRatings", table =>
                table.HasCheckConstraint(
                    "CK_ProductRatings_Rating",
                    "\"Rating\" BETWEEN 1 AND 5"));

            entity.HasKey(e => e.ProductRatingId);

            entity.Property(e => e.Rating)
                .IsRequired();

            entity.Property(e => e.Comment)
                .HasMaxLength(1000);

            entity.Property(e => e.CreatedAt)
                .IsRequired();

            entity.HasOne(e => e.User)
                .WithMany(e => e.ProductRatings)
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Product)
                .WithMany(e => e.Ratings)
                .HasForeignKey(e => e.ProductId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.OrderItem)
                .WithMany()
                .HasForeignKey(e => e.OrderItemId)
                .OnDelete(DeleteBehavior.Restrict);

            // One product rating per ordered item. Legacy ratings created before
            // the purchase link existed keep a null OrderItemId and are exempt.
            entity.HasIndex(e => e.OrderItemId)
                .HasDatabaseName("UX_ProductRatings_OrderItem")
                .HasFilter("\"OrderItemId\" IS NOT NULL")
                .IsUnique();

            entity.HasIndex(e => new { e.UserId, e.ProductId })
                .HasDatabaseName("IX_ProductRatings_User_Product");

            entity.HasIndex(e => e.ProductId);
        });

        modelBuilder.Entity<SellerReview>(entity =>
        {
            entity.ToTable("SellerReviews", table =>
                table.HasCheckConstraint(
                    "CK_SellerReviews_Rating",
                    "\"Rating\" BETWEEN 1 AND 5"));

            entity.HasKey(e => e.SellerReviewId);

            entity.Property(e => e.Rating)
                .IsRequired();

            entity.Property(e => e.Comment)
                .HasMaxLength(1000);

            entity.Property(e => e.CreatedAt)
                .IsRequired();

            entity.HasOne(e => e.Order)
                .WithMany()
                .HasForeignKey(e => e.OrderId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Seller)
                .WithMany()
                .HasForeignKey(e => e.SellerId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.Buyer)
                .WithMany()
                .HasForeignKey(e => e.BuyerId)
                .OnDelete(DeleteBehavior.Restrict);

            // One merchant review per order and seller.
            entity.HasIndex(e => new { e.OrderId, e.SellerId })
                .HasDatabaseName("UX_SellerReviews_Order_Seller")
                .IsUnique();

            entity.HasIndex(e => e.SellerId)
                .HasDatabaseName("IX_SellerReviews_SellerId");

            entity.HasIndex(e => e.BuyerId)
                .HasDatabaseName("IX_SellerReviews_BuyerId");
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("Users");
            entity.HasKey(e => e.UserId);

            entity.Property(e => e.ExternalIdentityId)
                .IsRequired()
                .HasMaxLength(200);

            entity.HasIndex(e => e.ExternalIdentityId)
                .IsUnique();

            entity.Property(e => e.DisplayName)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(e => e.PhoneNumber)
                .HasMaxLength(30);

            entity.Property(e => e.AvatarUrl)
                .HasMaxLength(2048);

            entity.Property(e => e.Role)
                .HasConversion<int>()
                .HasDefaultValue(UserRole.Buyer)
                .HasSentinel((UserRole)0)
                .IsRequired();
        });

        modelBuilder.Entity<SellerProfile>(entity =>
        {
            entity.ToTable("SellerProfiles", t =>
       t.HasCheckConstraint("CK_SellerProfiles_Status",
           "\"Status\" IN ('Pending','Approved','Rejected','Suspended')"));
            entity.HasKey(e => e.SellerId);

            entity.Property(e => e.UserId)
                .ValueGeneratedNever();

            entity.Property(e => e.Description)
                .HasMaxLength(1000);

            entity.Property(e => e.Title)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(e => e.PhoneNumber)
                .IsRequired()
                .HasMaxLength(30);

            entity.Property(e => e.Status)
                .HasConversion<string>()
                .HasMaxLength(20);

            entity.HasOne(e => e.User)
                .WithOne(e => e.SellerProfile)
                .HasForeignKey<SellerProfile>(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SellerSocialNetwork>(entity =>
        {
            entity.ToTable("SellerSocialNetworks", table =>
                table.HasCheckConstraint(
                    "CK_SellerSocialNetworks_Name",
                    "\"Name\" IN ('Facebook','Instagram','TikTok','X')"));
            entity.HasKey(e => e.SellerSocialNetworkId);

            entity.Property(e => e.Name)
                .HasConversion<string>()
                .HasMaxLength(20)
                .IsRequired();

            entity.Property(e => e.Url)
                .IsRequired()
                .HasMaxLength(2048);

            entity.HasOne(e => e.Seller)
                .WithMany(e => e.SocialNetworks)
                .HasForeignKey(e => e.SellerId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(e => new { e.SellerId, e.Name })
                .HasDatabaseName("UX_SellerSocialNetworks_Seller_Name")
                .IsUnique();
        });

        modelBuilder.Entity<SellerRequest>(entity =>
        {
            entity.ToTable("SellerRequests");
            entity.HasKey(e => e.SellerRequestId);

            entity.Property(e => e.Description)
                .IsRequired()
                .HasMaxLength(1000);

            entity.Property(e => e.Title)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(e => e.PhoneNumber)
                .IsRequired()
                .HasMaxLength(30);

            entity.Property(e => e.Status)
                .HasConversion<int>()
                .HasDefaultValue(SellerRequestStatus.Pending)
                .HasSentinel((SellerRequestStatus)0)
                .IsRequired();

            entity.Property(e => e.ReviewNote)
                .HasMaxLength(500);

            entity.Property(e => e.CreatedAt)
                .IsRequired();

            entity.HasOne(e => e.User)
                .WithMany(e => e.SellerRequests)
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.ReviewedByUser)
                .WithMany()
                .HasForeignKey(e => e.ReviewedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(e => e.UserId)
                .HasDatabaseName("UX_SellerRequests_UserId_Pending")
                .HasFilter("\"Status\" = 1")
                .IsUnique();
        });

        modelBuilder.Entity<SellerRequestSocialNetwork>(entity =>
        {
            entity.ToTable("SellerRequestSocialNetworks", table =>
                table.HasCheckConstraint(
                    "CK_SellerRequestSocialNetworks_Name",
                    "\"Name\" IN ('Facebook','Instagram','TikTok','X')"));
            entity.HasKey(e => e.SellerRequestSocialNetworkId);

            entity.Property(e => e.Name)
                .HasConversion<string>()
                .HasMaxLength(20)
                .IsRequired();

            entity.Property(e => e.Url)
                .IsRequired()
                .HasMaxLength(2048);

            entity.HasOne(e => e.SellerRequest)
                .WithMany(e => e.SocialNetworks)
                .HasForeignKey(e => e.SellerRequestId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(e => new { e.SellerRequestId, e.Name })
                .HasDatabaseName("UX_SellerRequestSocialNetworks_Request_Name")
                .IsUnique();
        });

        modelBuilder.Entity<Order>(entity =>
        {
            entity.ToTable("Orders", table =>
                table.HasCheckConstraint(
                    "CK_Orders_TotalAmount",
                    "\"TotalAmount\" >= 0"));

            entity.HasKey(e => e.OrderId);

            entity.Property(e => e.Status)
                .HasConversion<int>()
                .HasDefaultValue(OrderStatus.Pending)
                .HasSentinel((OrderStatus)0)
                .IsRequired();

            entity.Property(e => e.TotalAmount)
                .HasPrecision(12, 2)
                .IsRequired();

            entity.Property(e => e.IdempotencyKey)
                .HasMaxLength(128);

            entity.Property(e => e.CreatedAt)
                .IsRequired();

            entity.Property(e => e.UpdatedAt)
                .IsRequired();

            entity.HasOne(e => e.Buyer)
                .WithMany(e => e.Orders)
                .HasForeignKey(e => e.BuyerId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(e => e.BuyerId)
                .HasDatabaseName("IX_Orders_BuyerId");

            entity.HasIndex(e => new { e.BuyerId, e.IdempotencyKey })
                .HasDatabaseName("UX_Orders_BuyerId_IdempotencyKey")
                .IsUnique()
                .HasFilter("\"IdempotencyKey\" IS NOT NULL");
        });

        modelBuilder.Entity<OrderItem>(entity =>
        {
            entity.ToTable("OrderItems", table =>
            {
                table.HasCheckConstraint("CK_OrderItems_Quantity", "\"Quantity\" > 0");
                table.HasCheckConstraint("CK_OrderItems_UnitPrice", "\"UnitPrice\" >= 0");
            });

            entity.HasKey(e => e.OrderItemId);

            entity.Property(e => e.Quantity)
                .IsRequired();

            entity.Property(e => e.ProductName)
                .IsRequired()
                .HasMaxLength(150);

            entity.Property(e => e.UnitPrice)
                .HasPrecision(12, 2)
                .IsRequired();

            entity.Property(e => e.Currency)
                .IsRequired()
                .HasMaxLength(3);

            entity.HasOne(e => e.Order)
                .WithMany(e => e.Items)
                .HasForeignKey(e => e.OrderId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Product)
                .WithMany()
                .HasForeignKey(e => e.ProductId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.Seller)
                .WithMany()
                .HasForeignKey(e => e.SellerId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(e => e.ProductId)
                .HasDatabaseName("IX_OrderItems_ProductId");
        });
    }
}
