using Microsoft.EntityFrameworkCore;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.DataAccess.Seeding;

public static class DatabaseSeeder
{
    private static readonly Guid SellerUserId =
        Guid.Parse("10000000-0000-0000-0000-000000000001");

    internal static readonly Guid SellerProfileId =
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
                DisplayName = "Artesanías y Novedades Qatu",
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
            Description = "Fusión de productos tradicionales bolivianos, alimentos naturales y tecnología moderna.",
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
            "Textiles",
            "Tecnología",
            "Instrumentos Musicales"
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
            // 1. Tradicional - Alimentos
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
                        "https://picsum.photos/seed/qatu-cafe-1/640/420",
                        1),
                    CreateImage(
                        "30000000-0000-0000-0000-000000000002",
                        "https://picsum.photos/seed/qatu-cafe-2/640/420",
                        2)
                ]
            },
            // 2. Tradicional - Textiles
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
                        "https://picsum.photos/seed/qatu-chal-alpaca-1/640/420",
                        1)
                ]
            },
            // 3. Tradicional - Alimentos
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
                        "30000000-0000-0000-0000-000000000004",
                        "https://picsum.photos/seed/qatu-quinua-1/640/420",
                        1)
                ]
            },
            // 4. Tradicional - Artesanías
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
                        "30000000-0000-0000-0000-000000000005",
                        "https://picsum.photos/seed/qatu-ceramica-1/640/420",
                        1)
                ]
            },
            // 5. Tradicional - Textiles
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
                        "30000000-0000-0000-0000-000000000006",
                        "https://picsum.photos/seed/qatu-aguayo-1/640/420",
                        1)
                ]
            },
            // 6. Instrumento Musical
            new Product
            {
                Name = "Charango de Madera Naranjillo",
                Description = "Instrumento de cuerda tradicional andino, tallado a mano de una sola pieza.",
                Price = 450.00m,
                StockQuantity = 5,
                AdditionalInfoJson =
                    """{"material":"Madera Naranjillo","origin":"Cochabamba","handmade":true}""",
                SellerId = SellerProfileId,
                Status = ProductStatus.Published,
                Categories =
                [
                    categories["Artesanías"],
                    categories["Instrumentos Musicales"]
                ],
                Images =
                [
                    CreateImage(
                        "30000000-0000-0000-0000-000000000007",
                        "https://picsum.photos/seed/qatu-charango-1/640/420",
                        1)
                ]
            },
            // 7. Tecnología / Fusión
            new Product
            {
                Name = "Funda de Laptop 15\" con Aguayo",
                Description = "Funda protectora para computadora portátil, forrada en aguayo tradicional.",
                Price = 120.00m,
                StockQuantity = 20,
                AdditionalInfoJson =
                    """{"size":"15 inches","material":"Neopreno y Aguayo","handmade":false}""",
                SellerId = SellerProfileId,
                Status = ProductStatus.Published,
                Categories =
                [
                    categories["Tecnología"],
                    categories["Textiles"]
                ],
                Images =
                [
                    CreateImage(
                        "30000000-0000-0000-0000-000000000008",
                        "https://picsum.photos/seed/qatu-funda-1/640/420",
                        1)
                ]
            },
            // 8. Tecnología 
            new Product
            {
                Name = "Smartwatch 'Inti' Deportivo",
                Description = "Reloj inteligente con monitor de ritmo cardíaco y oxígeno, carátulas con arte andino personalizables.",
                Price = 280.00m,
                StockQuantity = 15,
                AdditionalInfoJson =
                    """{"battery":"250mAh","screen":"1.4 AMOLED","bluetooth":"5.1"}""",
                SellerId = SellerProfileId,
                Status = ProductStatus.Published,
                Categories = [categories["Tecnología"]],
                Images =
                [
                    CreateImage(
                        "30000000-0000-0000-0000-000000000009",
                        "https://picsum.photos/seed/qatu-smartwatch-1/640/420",
                        1)
                ]
            },
            // 9. Tecnología
            new Product
            {
                Name = "Auriculares Inalámbricos TWS 'Amaru'",
                Description = "Auriculares Bluetooth 5.3 con cancelación de ruido pasiva y excelente calidad de bajos.",
                Price = 165.00m,
                StockQuantity = 25,
                AdditionalInfoJson =
                    """{"type":"In-ear","batteryLifeHours":6,"caseBatteryHours":24}""",
                SellerId = SellerProfileId,
                Status = ProductStatus.Published,
                Categories = [categories["Tecnología"]],
                Images =
                [
                    CreateImage(
                        "30000000-0000-0000-0000-000000000010",
                        "https://picsum.photos/seed/qatu-auriculares-1/640/420",
                        1)
                ]
            },
            // 10. Tradicional - Alimentos
            new Product
            {
                Name = "Sal Rosada de Tarija",
                Description = "Sal de roca natural extraída del sur de Bolivia, ideal para parrilladas.",
                Price = 25.00m,
                StockQuantity = 40,
                AdditionalInfoJson =
                    """{"origin":"Entre Ríos, Tarija","weightGrams":500,"type":"Sal de roca"}""",
                SellerId = SellerProfileId,
                Status = ProductStatus.Published,
                Categories = [categories["Alimentos"]],
                Images =
                [
                    CreateImage(
                        "30000000-0000-0000-0000-000000000011",
                        "https://picsum.photos/seed/qatu-salrosada-1/640/420",
                        1)
                ]
            },
            // 11. Tradicional - Textiles
            new Product
            {
                Name = "Poncho Tarabuco",
                Description = "Poncho de alta calidad tejido a mano, originario de la cultura Yampara.",
                Price = 350.00m,
                StockQuantity = 4,
                AdditionalInfoJson =
                    """{"material":"Lana de oveja","handmade":true,"origin":"Chuquisaca"}""",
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
                        "30000000-0000-0000-0000-000000000012",
                        "https://picsum.photos/seed/qatu-poncho-1/640/420",
                        1)
                ]
            },
            // 12. Tecnología
            new Product
            {
                Name = "Teclado Mecánico 'Andes' RGB",
                Description = "Teclado mecánico switches red, con diseño y paleta de colores inspirada en la bandera Wiphala.",
                Price = 410.00m,
                StockQuantity = 10,
                AdditionalInfoJson =
                    """{"layout":"Español","switches":"Red","lighting":"RGB Personalizable"}""",
                SellerId = SellerProfileId,
                Status = ProductStatus.Published,
                Categories = [categories["Tecnología"]],
                Images =
                [
                    CreateImage(
                        "30000000-0000-0000-0000-000000000013",
                        "https://picsum.photos/seed/qatu-teclado-1/640/420",
                        1)
                ]
            },
            // 13. Alimentos
            new Product
            {
                Name = "Miel de Abeja del Chaco",
                Description = "Miel 100% pura y orgánica, extraída artesanalmente del Chaco chuquisaqueño.",
                Price = 45.00m,
                StockQuantity = 30,
                AdditionalInfoJson =
                    """{"origin":"Monteagudo","weightGrams":600,"organic":true}""",
                SellerId = SellerProfileId,
                Status = ProductStatus.Published,
                Categories = [categories["Alimentos"]],
                Images =
                [
                    CreateImage(
                        "30000000-0000-0000-0000-000000000014",
                        "https://picsum.photos/seed/qatu-miel-1/640/420",
                        1)
                ]
            },
            // 14. Instrumentos Musicales
            new Product
            {
                Name = "Zampoña Malta de Bambú",
                Description = "Instrumento de viento andino (Siku), afinado en Mi menor.",
                Price = 85.00m,
                StockQuantity = 12,
                AdditionalInfoJson =
                    """{"material":"Bambú","rows":2,"tubes":"7 y 6","tuning":"Mi menor"}""",
                SellerId = SellerProfileId,
                Status = ProductStatus.Published,
                Categories =
                [
                    categories["Artesanías"],
                    categories["Instrumentos Musicales"]
                ],
                Images =
                [
                    CreateImage(
                        "30000000-0000-0000-0000-000000000015",
                        "https://picsum.photos/seed/qatu-zampona-1/640/420",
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