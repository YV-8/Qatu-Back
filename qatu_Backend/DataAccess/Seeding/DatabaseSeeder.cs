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

    private static readonly Guid AdminUserId =
        Guid.Parse("10000000-0000-0000-0000-000000000004");

    private static readonly Guid SecondSellerUserId =
        Guid.Parse("10000000-0000-0000-0000-000000000005");

    private static readonly Guid BuyerThreeId =
        Guid.Parse("10000000-0000-0000-0000-000000000006");

    private static readonly Guid SupabaseBuyerOneId =
        Guid.Parse("44015e01-ab95-4129-b057-51ba202273d9");

    private static readonly Guid SupabaseBuyerTwoId =
        Guid.Parse("d94b3ead-7960-470a-9acf-2e1fa91008b4");

    private static readonly Guid SupabaseBuyerThreeId =
        Guid.Parse("e2ff0922-f9af-4262-90aa-fdf5b8e06886");

    private static readonly Guid SupabaseDiegoId =
        Guid.Parse("22c73702-9a3f-4879-9f76-47406bbf2172");

    internal static readonly Guid SecondSellerProfileId =
        Guid.Parse("20000000-0000-0000-0000-000000000002");

    public static async Task SeedAsync(
        ApplicationDbContext context,
        CancellationToken cancellationToken = default)
    {
        await SeedUsersAsync(context, cancellationToken);
        await SeedSellerProfileAsync(context, cancellationToken);
        await SeedSellerRequestsAsync(context, cancellationToken);
        var categories = await SeedCategoriesAsync(context, cancellationToken);
        await SeedProductsAsync(context, categories, cancellationToken);
        await SeedOrdersAsync(context, cancellationToken);
        await SeedRatingsAsync(context, cancellationToken);
    }

    private static async Task SeedUsersAsync(
        ApplicationDbContext context,
        CancellationToken cancellationToken)
    {
        var seedUsers = new[]
        {
            new User
            {
                UserId = SellerUserId,
                ExternalIdentityId = "seed-seller-qatu",
                DisplayName = "Artesanías y Novedades Qatu",
                PhoneNumber = "+591 70000001",
                Role = UserRole.Seller,
                IsActive = true
            },
            new User
            {
                UserId = BuyerOneId,
                ExternalIdentityId = "seed-buyer-ana",
                DisplayName = "Ana Flores",
                PhoneNumber = "+591 70000002",
                Role = UserRole.Buyer,
                IsActive = true
            },
            new User
            {
                UserId = BuyerTwoId,
                ExternalIdentityId = "seed-buyer-luis",
                DisplayName = "Luis Quispe",
                PhoneNumber = "+591 70000003",
                Role = UserRole.Buyer,
                IsActive = true
            },
            new User
            {
                UserId = AdminUserId,
                ExternalIdentityId = "seed-admin-qatu",
                DisplayName = "Admin Qatu",
                PhoneNumber = "+591 70000004",
                Role = UserRole.Admin,
                IsActive = true
            },
            new User
            {
                UserId = SecondSellerUserId,
                ExternalIdentityId = "seed-seller-andes",
                DisplayName = "Sabores y Arte de los Andes",
                PhoneNumber = "+591 70000005",
                Role = UserRole.Seller,
                IsActive = true
            },
            new User
            {
                UserId = BuyerThreeId,
                ExternalIdentityId = "seed-buyer-carla",
                DisplayName = "Carla Mendoza",
                PhoneNumber = "+591 70000006",
                Role = UserRole.Buyer,
                IsActive = true
            },
            new User
            {
                UserId = SupabaseBuyerOneId,
                ExternalIdentityId = "44015e01-ab95-4129-b057-51ba202273d9",
                DisplayName = "Comprador 1",
                PhoneNumber = "+591 70000011",
                Role = UserRole.Buyer,
                IsActive = true
            },
            new User
            {
                UserId = SupabaseBuyerTwoId,
                ExternalIdentityId = "d94b3ead-7960-470a-9acf-2e1fa91008b4",
                DisplayName = "Comprador 2",
                PhoneNumber = "+591 70000012",
                Role = UserRole.Buyer,
                IsActive = true
            },
            new User
            {
                UserId = SupabaseBuyerThreeId,
                ExternalIdentityId = "e2ff0922-f9af-4262-90aa-fdf5b8e06886",
                DisplayName = "Comprador 3",
                PhoneNumber = "+591 70000013",
                Role = UserRole.Buyer,
                IsActive = true
            },
            new User
            {
                UserId = SupabaseDiegoId,
                ExternalIdentityId = "22c73702-9a3f-4879-9f76-47406bbf2172",
                DisplayName = "Diego",
                PhoneNumber = "+591 70000014",
                Role = UserRole.Buyer,
                IsActive = true
            }
        };

        var externalIds = seedUsers
            .Select(user => user.ExternalIdentityId)
            .ToArray();

        var existingUsers = await context.Users
            .Where(user => externalIds.Contains(user.ExternalIdentityId))
            .ToDictionaryAsync(user => user.ExternalIdentityId, cancellationToken);

        foreach (var seedUser in seedUsers)
        {
            if (!existingUsers.TryGetValue(seedUser.ExternalIdentityId, out var existingUser))
            {
                context.Users.Add(seedUser);
            }
            else if (existingUser.Role != seedUser.Role)
            {
                existingUser.Role = seedUser.Role;
            }
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    private static async Task SeedSellerProfileAsync(
        ApplicationDbContext context,
        CancellationToken cancellationToken)
    {
        var existingSellerUserIds = await context.SellerProfiles
            .Where(seller =>
                seller.UserId == SellerUserId ||
                seller.UserId == SecondSellerUserId)
            .Select(seller => seller.UserId)
            .ToListAsync(cancellationToken);

        if (!existingSellerUserIds.Contains(SellerUserId))
        {
            context.SellerProfiles.Add(new SellerProfile
            {
                SellerId = SellerProfileId,
                UserId = SellerUserId,
                Title = "Productos Qatu Bolivia",
                PhoneNumber = "+591 70000001",
                Description = "Fusión de productos tradicionales bolivianos, alimentos naturales y tecnología moderna.",
                Status = SellerStatus.Approved
            });
        }

        if (!existingSellerUserIds.Contains(SecondSellerUserId))
        {
            context.SellerProfiles.Add(new SellerProfile
            {
                SellerId = SecondSellerProfileId,
                UserId = SecondSellerUserId,
                Title = "Sabores y Arte de los Andes",
                PhoneNumber = "+591 70000005",
                Description = "Especialistas en tecnología andina, alimentos regionales y música folklórica boliviana.",
                Status = SellerStatus.Approved
            });
        }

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
            "Instrumentos Musicales",
            "Hogar",
            "Belleza y Cuidado Personal",
            "Juguetes",
            "Deportes",
            "Accesorios"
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

        var existingProducts = await context.Products
            .Where(product =>
                (product.SellerId == SellerProfileId ||
                 product.SellerId == SecondSellerProfileId) &&
                productNames.Contains(product.Name))
            .ToDictionaryAsync(product => product.Name, cancellationToken);

        foreach (var seedProduct in products)
        {
            if (!existingProducts.TryGetValue(seedProduct.Name, out var existingProduct))
            {
                context.Products.Add(seedProduct);
            }
            else if (existingProduct.SellerId != seedProduct.SellerId)
            {
                existingProduct.SellerId = seedProduct.SellerId;
            }
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    private static IReadOnlyCollection<Product> CreateProducts(
        IReadOnlyDictionary<string, Category> categories)
    {
        return
        [
            // --- VENDEDOR 1: Artesanías y Novedades Qatu (Productos 1 al 7) ---
            // 1. Tradicional - Alimentos
            new Product
            {
                Name = "Café de los Yungas",
                Description = "Café boliviano tostado de altura, presentación de 500 g.",
                Price = 58.50m,
                StockQuantity = 35,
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

            // --- VENDEDOR 2: Sabores y Arte de los Andes (Productos 8 al 14) ---
            // 8. Tecnología
            new Product
            {
                Name = "Smartwatch 'Inti' Deportivo",
                Description = "Reloj inteligente con monitor de ritmo cardíaco y oxígeno, carátulas con arte andino personalizables.",
                Price = 280.00m,
                StockQuantity = 15,
                SellerId = SecondSellerProfileId,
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
                SellerId = SecondSellerProfileId,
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
                SellerId = SecondSellerProfileId,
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
                SellerId = SecondSellerProfileId,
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
                SellerId = SecondSellerProfileId,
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
                SellerId = SecondSellerProfileId,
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
                SellerId = SecondSellerProfileId,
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

    private static async Task SeedSellerRequestsAsync(
        ApplicationDbContext context,
        CancellationToken cancellationToken)
    {
        var hasRequest = await context.SellerRequests.AnyAsync(
            request => request.UserId == SupabaseDiegoId,
            cancellationToken);

        if (hasRequest)
        {
            return;
        }

        context.SellerRequests.Add(new SellerRequest
        {
            UserId = SupabaseDiegoId,
            Title = "Tienda Diego",
            PhoneNumber = "+591 70000014",
            Description = "Venta de productos locales y tecnología en Qatu.",
            Status = SellerRequestStatus.Pending,
            CreatedAt = DateTime.UtcNow,
            SocialNetworks =
            [
                new SellerRequestSocialNetwork
                {
                    Name = SocialNetworkName.Instagram,
                    Url = "https://instagram.com/diego.qatu"
                }
            ]
        });

        await context.SaveChangesAsync(cancellationToken);
    }

    private static async Task SeedOrdersAsync(
        ApplicationDbContext context,
        CancellationToken cancellationToken)
    {
        var publishedProduct = await context.Products
            .Where(product => product.Status == ProductStatus.Published)
            .OrderBy(product => product.ProductId)
            .FirstOrDefaultAsync(cancellationToken);

        if (publishedProduct is null)
        {
            return;
        }

        Guid[] buyers =
        [
            BuyerOneId,
            BuyerTwoId,
            BuyerThreeId,
            SupabaseBuyerOneId,
            SupabaseBuyerTwoId,
            SupabaseBuyerThreeId
        ];
        foreach (var buyerId in buyers)
        {
            var hasOrder = await context.OrderItems.AnyAsync(
                item => item.ProductId == publishedProduct.ProductId
                    && item.Order.BuyerId == buyerId,
                cancellationToken);

            if (!hasOrder)
            {
                context.Orders.Add(new Order
                {
                    BuyerId = buyerId,
                    Status = OrderStatus.Paid,
                    TotalAmount = publishedProduct.Price,
                    Items =
                    [
                        new OrderItem
                        {
                            ProductId = publishedProduct.ProductId,
                            SellerId = publishedProduct.SellerId,
                            Quantity = 1,
                            ProductName = publishedProduct.Name,
                            UnitPrice = publishedProduct.Price,
                            Currency = publishedProduct.Currency
                        }
                    ]
                });
            }
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    private static async Task SeedRatingsAsync(
        ApplicationDbContext context,
        CancellationToken cancellationToken)
    {
        var products = await context.Products
            .Where(product =>
                product.SellerId == SellerProfileId ||
                product.SellerId == SecondSellerProfileId)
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
