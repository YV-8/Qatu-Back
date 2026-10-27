using Microsoft.EntityFrameworkCore;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.DataAccess.Seeding;

public static class DatabaseSeeder
{
    private static readonly Guid SellerUserId =
        Guid.Parse("10000000-0000-0000-0000-000000000001");

    private static readonly Guid SellerProfileId =
        Guid.Parse("20000000-0000-0000-0000-000000000001");

    private static readonly Guid BuyerOneId =
        Guid.Parse("10000000-0000-0000-0000-000000000002");

    private static readonly Guid BuyerTwoId =
        Guid.Parse("10000000-0000-0000-0000-000000000003");

    public static async Task SeedAsync(
        ApplicationDbContext context,
        CancellationToken cancellationToken = default)
    {
        await SeedUsersAsync(context, cancellationToken);
        await SeedSellerProfileAsync(context, cancellationToken);
        var categories = await SeedCategoriesAsync(context, cancellationToken);
        await SeedProductsAsync(context, categories, cancellationToken);
        await SeedRatingsAsync(context, cancellationToken);
    }

    private static async Task SeedUsersAsync(
        ApplicationDbContext context,
        CancellationToken cancellationToken)
    {
        var externalIds = new[]
        {
            "seed-seller-qatu",
            "seed-buyer-ana",
            "seed-buyer-luis"
        };

        var existingExternalIds = await context.Users
            .Where(user => externalIds.Contains(user.ExternalIdentityId))
            .Select(user => user.ExternalIdentityId)
            .ToListAsync(cancellationToken);

        if (!existingExternalIds.Contains("seed-seller-qatu"))
        {
            context.Users.Add(new User
            {
                UserId = SellerUserId,
                ExternalIdentityId = "seed-seller-qatu",
                DisplayName = "Artesanías Qatu",
                PhoneNumber = "+591 70000001",
                IsActive = true
            });
        }

        if (!existingExternalIds.Contains("seed-buyer-ana"))
        {
            context.Users.Add(new User
            {
                UserId = BuyerOneId,
                ExternalIdentityId = "seed-buyer-ana",
                DisplayName = "Ana Flores",
                PhoneNumber = "+591 70000002",
                IsActive = true
            });
        }

        if (!existingExternalIds.Contains("seed-buyer-luis"))
        {
            context.Users.Add(new User
            {
                UserId = BuyerTwoId,
                ExternalIdentityId = "seed-buyer-luis",
                DisplayName = "Luis Quispe",
                PhoneNumber = "+591 70000003",
                IsActive = true
            });
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    private static async Task SeedSellerProfileAsync(
        ApplicationDbContext context,
        CancellationToken cancellationToken)
    {
        var exists = await context.SellerProfiles
            .AnyAsync(
                seller => seller.UserId == SellerUserId,
                cancellationToken);

        if (exists)
        {
            return;
        }

        context.SellerProfiles.Add(new SellerProfile
        {
            SellerId = SellerProfileId,
            UserId = SellerUserId,
            Description = "Productos bolivianos artesanales y naturales.",
            Status = SellerStatus.Approved
        });

        await context.SaveChangesAsync(cancellationToken);
    }

    private static async Task<IReadOnlyDictionary<string, Category>>
        SeedCategoriesAsync(
            ApplicationDbContext context,
            CancellationToken cancellationToken)
    {
        var categoryNames = new[]
        {
            "Alimentos",
            "Artesanías",
            "Textiles"
        };

        var categories = await context.Categories
            .Where(category => categoryNames.Contains(category.Name))
            .ToListAsync(cancellationToken);

        foreach (var name in categoryNames.Except(
                     categories.Select(category => category.Name)))
        {
            var category = new Category { Name = name };
            context.Categories.Add(category);
            categories.Add(category);
        }

        await context.SaveChangesAsync(cancellationToken);

        return categories.ToDictionary(category => category.Name);
    }

    private static async Task SeedProductsAsync(
        ApplicationDbContext context,
        IReadOnlyDictionary<string, Category> categories,
        CancellationToken cancellationToken)
    {
        var products = CreateProducts(categories);

        var productNames = products
            .Select(product => product.Name)
            .ToArray();

        var existingNames = await context.Products
            .Where(product =>
                product.SellerId == SellerProfileId &&
                productNames.Contains(product.Name))
            .Select(product => product.Name)
            .ToListAsync(cancellationToken);

        context.Products.AddRange(
            products.Where(product => !existingNames.Contains(product.Name)));

        await context.SaveChangesAsync(cancellationToken);
    }

    private static IReadOnlyCollection<Product> CreateProducts(
        IReadOnlyDictionary<string, Category> categories)
    {
        return
        [
            new Product
            {
                Name = "Café de los Yungas",
                Description = "Café boliviano tostado de altura, presentación de 500 g.",
                Price = 58.50m,
                StockQuantity = 35,
                AdditionalInfoJson =
                    """{"origin":"Yungas, La Paz","weightGrams":500,"roast":"Medio"}""",
                SellerId = SellerProfileId,
                Status = ProductStatus.Published,
                Categories = [categories["Alimentos"]],
                Images =
                [
                    CreateImage(
                        "30000000-0000-0000-0000-000000000001",
                        "https://images.example.com/qatu/cafe-yungas-1.webp",
                        1),
                    CreateImage(
                        "30000000-0000-0000-0000-000000000002",
                        "https://images.example.com/qatu/cafe-yungas-2.webp",
                        2)
                ]
            },
            new Product
            {
                Name = "Chal de alpaca",
                Description = "Chal tejido por artesanos bolivianos con fibra de alpaca.",
                Price = 185.00m,
                StockQuantity = 12,
                AdditionalInfoJson =
                    """{"material":"Fibra de alpaca","color":"Natural","origin":"Oruro"}""",
                SellerId = SellerProfileId,
                Status = ProductStatus.Published,
                Categories =
                [
                    categories["Artesanías"],
                    categories["Textiles"]
                ],
                Images =
                [
                    CreateImage(
                        "30000000-0000-0000-0000-000000000003",
                        "https://images.example.com/qatu/chal-alpaca-1.webp",
                        1),
                    CreateImage(
                        "30000000-0000-0000-0000-000000000004",
                        "https://images.example.com/qatu/chal-alpaca-2.webp",
                        2)
                ]
            },
            new Product
            {
                Name = "Quinua real orgánica",
                Description = "Quinua real del altiplano sur, presentación de 1 kg.",
                Price = 32.90m,
                StockQuantity = 50,
                AdditionalInfoJson =
                    """{"origin":"Uyuni, Potosí","weightGrams":1000,"organic":true}""",
                SellerId = SellerProfileId,
                Status = ProductStatus.Published,
                Categories = [categories["Alimentos"]],
                Images =
                [
                    CreateImage(
                        "30000000-0000-0000-0000-000000000005",
                        "https://images.example.com/qatu/quinua-real-1.webp",
                        1)
                ]
            },
            new Product
            {
                Name = "Tazón de cerámica andina",
                Description = "Pieza de cerámica pintada a mano con motivos andinos.",
                Price = 74.00m,
                StockQuantity = 18,
                AdditionalInfoJson =
                    """{"material":"Cerámica","handmade":true,"origin":"Chuquisaca"}""",
                SellerId = SellerProfileId,
                Status = ProductStatus.Published,
                Categories = [categories["Artesanías"]],
                Images =
                [
                    CreateImage(
                        "30000000-0000-0000-0000-000000000006",
                        "https://images.example.com/qatu/ceramica-andina-1.webp",
                        1)
                ]
            },
            new Product
            {
                Name = "Aguayo tradicional",
                Description = "Textil tradicional boliviano de colores vivos.",
                Price = 145.00m,
                StockQuantity = 9,
                AdditionalInfoJson =
                    """{"material":"Lana y algodón","dimensions":{"widthCm":90,"lengthCm":120}}""",
                SellerId = SellerProfileId,
                Status = ProductStatus.Published,
                Categories =
                [
                    categories["Artesanías"],
                    categories["Textiles"]
                ],
                Images =
                [
                    CreateImage(
                        "30000000-0000-0000-0000-000000000007",
                        "https://images.example.com/qatu/aguayo-1.webp",
                        1)
                ]
            }
        ];
    }

    private static ProductImage CreateImage(
        string id,
        string url,
        int displayOrder)
    {
        return new ProductImage
        {
            ProductImageId = Guid.Parse(id),
            Url = url,
            DisplayOrder = displayOrder
        };
    }

    private static async Task SeedRatingsAsync(
        ApplicationDbContext context,
        CancellationToken cancellationToken)
    {
        var products = await context.Products
            .Where(product => product.SellerId == SellerProfileId)
            .OrderBy(product => product.ProductId)
            .ToListAsync(cancellationToken);

        foreach (var product in products)
        {
            await AddRatingIfMissingAsync(
                context,
                product.ProductId,
                BuyerOneId,
                5,
                cancellationToken);

            await AddRatingIfMissingAsync(
                context,
                product.ProductId,
                BuyerTwoId,
                product.ProductId % 2 == 0 ? 4 : 5,
                cancellationToken);
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    private static async Task AddRatingIfMissingAsync(
        ApplicationDbContext context,
        int productId,
        Guid userId,
        int rating,
        CancellationToken cancellationToken)
    {
        var exists = await context.ProductRatings.AnyAsync(
            productRating =>
                productRating.ProductId == productId &&
                productRating.UserId == userId,
            cancellationToken);

        if (!exists)
        {
            context.ProductRatings.Add(new ProductRating
            {
                ProductId = productId,
                UserId = userId,
                Rating = rating
            });
        }
    }
}
