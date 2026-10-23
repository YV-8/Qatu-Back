using Microsoft.EntityFrameworkCore;
using qatu_Backend.Domain.Entities;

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
    public DbSet<User> Users { get; set; }
    public DbSet<SellerProfile> SellerProfiles { get; set; }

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
            entity.ToTable("Products");
            entity.HasKey(e => e.ProductId);

            entity.Property(e => e.Name)
                .IsRequired()
                .HasMaxLength(150);

            entity.Property(e => e.Description)
                .HasMaxLength(2000);

            entity.Property(e => e.Price)
                .HasPrecision(12, 2);

            entity.Property(e => e.AdditionalInfoJson)
                .HasColumnType("jsonb")
                .HasDefaultValue("{}");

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

            entity.Property(e => e.AltText)
                .HasMaxLength(250);

            entity.HasOne(e => e.Product)
                .WithMany(e => e.Images)
                .HasForeignKey(e => e.ProductId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(e => new { e.ProductId, e.DisplayOrder })
                .IsUnique();

            entity.HasIndex(e => new { e.ProductId, e.IsPrimary })
                .IsUnique()
                .HasFilter("\"IsPrimary\" = TRUE");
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
        });

        modelBuilder.Entity<SellerProfile>(entity =>
        {
            entity.ToTable("SellerProfiles", t =>
       t.HasCheckConstraint("CK_SellerProfiles_Status",
           "\"Status\" IN ('Pending','Approved','Rejected','Suspended')"));
            entity.HasKey(e => e.UserId);

            entity.Property(e => e.UserId)
                .ValueGeneratedNever();

            entity.Property(e => e.Description)
                .HasMaxLength(1000);

            entity.Property(e => e.Status)
                .HasConversion<string>()
                .HasMaxLength(20);

            entity.HasOne(e => e.User)
                .WithOne(e => e.SellerProfile)
                .HasForeignKey<SellerProfile>(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
