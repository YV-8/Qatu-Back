using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using qatu_Backend.Api.Controllers;
using qatu_Backend.Api.Security;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.Bussiness.Services;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;
using qatu_Backend.Domain.Interfaces;

namespace qatu_Backend.UnitTests.Bussiness;

public sealed class PaymentPostgresFactAttribute : FactAttribute
{
    public PaymentPostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(
            Environment.GetEnvironmentVariable("QATU_PAYMENT_TEST_CONNECTION")))
        {
            Skip = "Set QATU_PAYMENT_TEST_CONNECTION to a dedicated qatu_test PostgreSQL database.";
        }
    }
}

[CollectionDefinition("Simulated payment PostgreSQL")]
public sealed class PaymentPostgresCollection : ICollectionFixture<PaymentPostgresFixture>;

public sealed class PaymentPostgresFixture : IAsyncLifetime
{
    private DbContextOptions<ApplicationDbContext> _options = null!;

    public async Task InitializeAsync()
    {
        var connectionString = Environment.GetEnvironmentVariable("QATU_PAYMENT_TEST_CONNECTION")
            ?? throw new InvalidOperationException("The PostgreSQL test connection is missing.");
        if (new NpgsqlConnectionStringBuilder(connectionString).Database != "qatu_test")
        {
            throw new InvalidOperationException("Payment tests must use a dedicated database named qatu_test.");
        }

        _options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(connectionString)
            .Options;
        await using var db = CreateContext();
        await db.Database.EnsureCreatedAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public ApplicationDbContext CreateContext(params IInterceptor[] interceptors) => new(
        new DbContextOptionsBuilder<ApplicationDbContext>(_options)
            .AddInterceptors(interceptors)
            .Options);
}

[Collection("Simulated payment PostgreSQL")]
public sealed class SimulatedPaymentPostgresTests(PaymentPostgresFixture fixture)
{
    [PaymentPostgresFact]
    public async Task Payment_SucceedsOnceAndPreservesOrderSnapshot()
    {
        var (buyerId, productId, orderId) = await CreateOrderAsync(stock: 5, quantity: 2);
        await using var db = fixture.CreateContext();
        await db.Products.Where(product => product.ProductId == productId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(product => product.Name, "Changed")
                .SetProperty(product => product.Price, 99m));

        var service = new OrderService(db);
        var result = await service.PaymentAsync(orderId, buyerId);
        var retry = await service.PaymentAsync(orderId, buyerId);

        Assert.NotNull(result);
        Assert.NotNull(retry);
        Assert.Equal("paid", result.Status);
        Assert.Equal("paid", retry.Status);
        Assert.Equal("Original", Assert.Single(result.Items).ProductName);
        Assert.Equal(10m, Assert.Single(result.Items).UnitPrice);
        Assert.Equal(3, await StockAsync(db, productId));
        Assert.Equal(OrderStatus.Paid, await StatusAsync(db, orderId));
    }

    [PaymentPostgresFact]
    public async Task Payment_InsufficientStockRejectsWithoutDeductingAndCanRetryAfterRestock()
    {
        // Arrange
        var (buyerId, productId, orderId) = await CreateOrderAsync(stock: 4, quantity: 3);
        await using var db = fixture.CreateContext();
        await db.Products.Where(product => product.ProductId == productId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(product => product.StockQuantity, 2));
        var service = new OrderService(db);

        // Act
        var error = await Assert.ThrowsAsync<OrderException>(() => service.PaymentAsync(orderId, buyerId));

        // Assert
        Assert.Equal(409, error.StatusCode);
        Assert.Equal("INSUFFICIENT_STOCK", error.Code);
        Assert.Equal(2, error.AvailableQuantity);
        Assert.Equal(productId, error.ProductId);
        Assert.Equal(2, await StockAsync(db, productId));
        Assert.Equal(OrderStatus.Pending, await StatusAsync(db, orderId));

        await db.Products.Where(product => product.ProductId == productId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(product => product.StockQuantity, 5));
        var retry = await service.PaymentAsync(orderId, buyerId);
        Assert.Equal("paid", retry!.Status);
        Assert.Equal(2, await StockAsync(db, productId));
    }

    [PaymentPostgresFact]
    public async Task ConcurrentPayments_ForSameOrderDeductOnlyOnce()
    {
        var (buyerId, productId, orderId) = await CreateOrderAsync(stock: 2, quantity: 1);
        await using var first = fixture.CreateContext();
        await using var second = fixture.CreateContext();

        var results = await Task.WhenAll(
            new OrderService(first).PaymentAsync(orderId, buyerId),
            new OrderService(second).PaymentAsync(orderId, buyerId));

        Assert.All(results, order => Assert.Equal("paid", order!.Status));
        Assert.Equal(1, await StockAsync(first, productId));
    }

    [PaymentPostgresFact]
    public async Task ConcurrentPayments_ForDifferentOrdersCannotOversell()
    {
        var (buyerId, productId, firstOrderId) = await CreateOrderAsync(stock: 1, quantity: 1);
        await using var setup = fixture.CreateContext();
        var secondOrder = await new OrderService(setup).CreateAsync(
            buyerId,
            Guid.NewGuid().ToString(),
            new CreateOrderRequestDto { ProductId = productId, Quantity = 1 });
        await using var first = fixture.CreateContext();
        await using var second = fixture.CreateContext();

        var results = await Task.WhenAll(
            PurchaseOutcomeAsync(async () => await new OrderService(first).PaymentAsync(firstOrderId, buyerId)),
            PurchaseOutcomeAsync(async () => await new OrderService(second).PaymentAsync(secondOrder.OrderId, buyerId)));

        Assert.Equal(new[] { "conflict", "paid" },
            results.OrderBy(status => status).ToArray());
        Assert.Equal(0, await StockAsync(first, productId));
    }

    [PaymentPostgresFact]
    public async Task CreateAndPay_ConcurrentRetriesWithSameKeyCreateAndDeductOnlyOnce()
    {
        var (buyerId, productId, _) = await CreateOrderAsync(stock: 2, quantity: 1);
        var key = Guid.NewGuid().ToString();
        var request = new CreateOrderRequestDto { ProductId = productId, Quantity = 1 };
        await using var first = fixture.CreateContext();
        await using var second = fixture.CreateContext();

        var results = await Task.WhenAll(
            new OrderService(first).CreateAndPayAsync(buyerId, key, request),
            new OrderService(second).CreateAndPayAsync(buyerId, key, request));

        Assert.All(results, order => Assert.Equal("paid", order.Status));
        Assert.Equal(results[0].OrderId, results[1].OrderId);
        Assert.Equal(1, await StockAsync(first, productId));
        Assert.Equal(1, await first.Orders.CountAsync(order =>
            order.BuyerId == buyerId && order.IdempotencyKey == key));
    }

    [PaymentPostgresFact]
    public async Task CreateAndPay_ConcurrentDifferentOrdersCannotOversell()
    {
        var (buyerId, productId, _) = await CreateOrderAsync(stock: 1, quantity: 1);
        var request = new CreateOrderRequestDto { ProductId = productId, Quantity = 1 };
        await using var first = fixture.CreateContext();
        await using var second = fixture.CreateContext();

        var results = await Task.WhenAll(
            PurchaseOutcomeAsync(async () => await new OrderService(first).CreateAndPayAsync(buyerId, Guid.NewGuid().ToString(), request)),
            PurchaseOutcomeAsync(async () => await new OrderService(second).CreateAndPayAsync(buyerId, Guid.NewGuid().ToString(), request)));

        Assert.Equal(new[] { "conflict", "paid" },
            results.OrderBy(status => status).ToArray());
        Assert.Equal(0, await StockAsync(first, productId));
    }

    [PaymentPostgresFact]
    public async Task CreateAndPay_ConcurrentCartsInDifferentOrdersCannotOversell()
    {
        var (buyerId, productId, _) = await CreateOrderAsync(stock: 1, quantity: 1);
        await using var setup = fixture.CreateContext();
        var sellerId = await setup.Products.Where(product => product.ProductId == productId)
            .Select(product => product.SellerId).SingleAsync();
        var secondProduct = new Product
        {
            Name = "Second",
            Price = 5m,
            StockQuantity = 1,
            SellerId = sellerId,
            Status = ProductStatus.Published
        };
        setup.Products.Add(secondProduct);
        await setup.SaveChangesAsync();
        var firstItem = new CreateOrderItemRequestDto { ProductId = productId, Quantity = 1 };
        var secondItem = new CreateOrderItemRequestDto { ProductId = secondProduct.ProductId, Quantity = 1 };
        await using var first = fixture.CreateContext();
        await using var second = fixture.CreateContext();

        var results = await Task.WhenAll(
            PurchaseOutcomeAsync(async () => await new OrderService(first).CreateAndPayAsync(buyerId, Guid.NewGuid().ToString(),
                new CreateOrderRequestDto { Items = [firstItem, secondItem] })),
            PurchaseOutcomeAsync(async () => await new OrderService(second).CreateAndPayAsync(buyerId, Guid.NewGuid().ToString(),
                new CreateOrderRequestDto { Items = [secondItem, firstItem] })));

        Assert.Equal(new[] { "conflict", "paid" },
            results.OrderBy(status => status).ToArray());
        Assert.Equal(0, await StockAsync(first, productId));
        Assert.Equal(0, await StockAsync(first, secondProduct.ProductId));
    }

    [PaymentPostgresFact]
    public async Task CreateAndPay_FiftyConcurrentPurchasesForLastUnitOnlyOneIsPaid()
    {
        var (buyerId, productId, _) = await CreateOrderAsync(stock: 1, quantity: 1);
        var barrier = new OrderCreationBarrier(50);
        var request = new CreateOrderRequestDto { ProductId = productId, Quantity = 1 };
        var keys = Enumerable.Range(0, 50).Select(_ => Guid.NewGuid().ToString()).ToArray();

        var results = await Task.WhenAll(keys.Select(async key =>
        {
            await using var db = fixture.CreateContext(barrier);
            return await PurchaseOutcomeAsync(async () => await new OrderService(db).CreateAndPayAsync(buyerId, key, request));
        })).WaitAsync(TimeSpan.FromSeconds(90));

        Assert.Single(results.Where(status => status == "paid"));
        Assert.Equal(49, results.Count(status => status == "conflict"));
        await using var verification = fixture.CreateContext();
        Assert.Equal(0, await StockAsync(verification, productId));
        Assert.Equal(ProductStatus.OutOfStock, await verification.Products
            .Where(product => product.ProductId == productId)
            .Select(product => product.Status).SingleAsync());
        Assert.Equal(1, await verification.Orders.CountAsync(order =>
            order.BuyerId == buyerId && keys.Contains(order.IdempotencyKey!)));
    }

    [PaymentPostgresFact]
    public async Task CreateAndPay_OrderInsertFailureLeavesStockUnchanged()
    {
        var (_, productId, _) = await CreateOrderAsync(stock: 1, quantity: 1);
        var key = Guid.NewGuid().ToString();
        await using var db = fixture.CreateContext();
        var notifier = new RecordingStockNotifier();

        // A missing buyer forces the order insert to violate its foreign key.
        await Assert.ThrowsAsync<DbUpdateException>(() => new OrderService(db, notifier)
            .CreateAndPayAsync(Guid.NewGuid(), key,
                new CreateOrderRequestDto { ProductId = productId, Quantity = 1 }));

        await using var verification = fixture.CreateContext();
        Assert.Equal(1, await StockAsync(verification, productId));
        Assert.False(await verification.Orders.AnyAsync(order => order.IdempotencyKey == key));
        Assert.Empty(notifier.Updates);
    }

    [PaymentPostgresFact]
    public Task CreateAndPay_OrderStatusFailureRollsBackOrderAndStock() =>
        AssertPaymentFailureRollsBackAsync(productCount: 1, failOnSecondProduct: false);

    [PaymentPostgresFact]
    public Task CreateAndPay_SecondProductFailureRollsBackFirstDeduction() =>
        AssertPaymentFailureRollsBackAsync(productCount: 2, failOnSecondProduct: true);

    private async Task AssertPaymentFailureRollsBackAsync(int productCount, bool failOnSecondProduct)
    {
        var (buyerId, productId, _) = await CreateOrderAsync(stock: 1, quantity: 1);
        var productIds = new List<int> { productId };
        await using (var setup = fixture.CreateContext())
        {
            var sellerId = await setup.Products.Where(product => product.ProductId == productId)
                .Select(product => product.SellerId).SingleAsync();
            for (var i = 1; i < productCount; i++)
            {
                var product = new Product
                {
                    Name = "Additional product",
                    Price = 5m,
                    StockQuantity = 1,
                    SellerId = sellerId,
                    Status = ProductStatus.Published
                };
                setup.Products.Add(product);
                await setup.SaveChangesAsync();
                productIds.Add(product.ProductId);
            }
        }

        var failure = new PaymentFailureInterceptor(failOnSecondProduct);
        var notifier = new RecordingStockNotifier();
        var key = Guid.NewGuid().ToString();
        await using var db = fixture.CreateContext(failure);
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new OrderService(db, notifier).CreateAndPayAsync(buyerId, key,
                new CreateOrderRequestDto
                {
                    Items = productIds.Select(id => new CreateOrderItemRequestDto
                        { ProductId = id, Quantity = 1 }).ToArray()
                }));

        Assert.Equal("Injected payment failure.", exception.Message);
        Assert.Equal(1, failure.SuccessfulStockUpdates);
        await using var verification = fixture.CreateContext();
        var products = await verification.Products.AsNoTracking()
            .Where(product => productIds.Contains(product.ProductId)).ToListAsync();
        Assert.All(products, product =>
        {
            Assert.Equal(1, product.StockQuantity);
            Assert.Equal(ProductStatus.Published, product.Status);
        });
        Assert.False(await verification.Orders.AnyAsync(order => order.IdempotencyKey == key));
        Assert.False(await verification.OrderItems.AnyAsync(item =>
            item.Order.BuyerId == buyerId && item.Order.IdempotencyKey == key));
        Assert.Empty(notifier.Updates);
    }

    [PaymentPostgresFact]
    public async Task CreateAndPay_NotifiesOnlyAfterCommitAndDoesNotNotifyOnRetry()
    {
        var (buyerId, productId, _) = await CreateOrderAsync(stock: 1, quantity: 1);
        var key = Guid.NewGuid().ToString();
        var notifier = new RecordingStockNotifier(async () =>
        {
            // An independent connection can only see the committed purchase.
            await using var verification = fixture.CreateContext();
            Assert.Equal(0, await StockAsync(verification, productId));
            Assert.True(await verification.Orders.AnyAsync(order =>
                order.BuyerId == buyerId && order.IdempotencyKey == key
                && order.Status == OrderStatus.Paid));
        });
        await using var db = fixture.CreateContext();
        var service = new OrderService(db, notifier);
        var request = new CreateOrderRequestDto { ProductId = productId, Quantity = 1 };

        await service.CreateAndPayAsync(buyerId, key, request);
        await service.CreateAndPayAsync(buyerId, key, request);

        var update = Assert.Single(notifier.Updates);
        Assert.Equal((productId, 0, ProductStatus.OutOfStock), update);
    }

    [PaymentPostgresFact]
    public async Task ProductCurrency_RejectsNonUsdAtDatabaseLevel()
    {
        var (_, productId, _) = await CreateOrderAsync(stock: 1, quantity: 1);
        await using var db = fixture.CreateContext();

        var exception = await Assert.ThrowsAsync<PostgresException>(() =>
            db.Products.Where(product => product.ProductId == productId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(product => product.Currency, "EUR")));

        Assert.Equal(PostgresErrorCodes.CheckViolation, exception.SqlState);
        Assert.Equal("CK_Products_Currency_USD", exception.ConstraintName);
    }

    [PaymentPostgresFact]
    public async Task CreateAndPay_RetryOfExistingCompletedOrderDoesNotDeductStock()
    {
        var (buyerId, productId, _) = await CreateOrderAsync(stock: 2, quantity: 1);
        var key = Guid.NewGuid().ToString();
        var request = new CreateOrderRequestDto { ProductId = productId, Quantity = 1 };
        await using var db = fixture.CreateContext();
        var service = new OrderService(db);
        var order = await service.CreateAndPayAsync(buyerId, key, request);
        await db.Orders.Where(candidate => candidate.OrderId == order.OrderId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(candidate => candidate.Status, OrderStatus.Completed));

        var retry = await service.CreateAndPayAsync(buyerId, key, request);

        Assert.Equal(order.OrderId, retry.OrderId);
        Assert.Equal("completed", retry.Status);
        Assert.Equal(1, await StockAsync(db, productId));
    }

    [PaymentPostgresFact]
    public async Task CreateAndPay_RetryOfExistingPendingOrderProcessesIt()
    {
        var (buyerId, productId, orderId) = await CreateOrderAsync(stock: 2, quantity: 1);
        await using var db = fixture.CreateContext();
        var key = await db.Orders.Where(order => order.OrderId == orderId)
            .Select(order => order.IdempotencyKey).SingleAsync();
        var request = new CreateOrderRequestDto { ProductId = productId, Quantity = 1 };

        var result = await new OrderService(db).CreateAndPayAsync(buyerId, key, request);

        Assert.Equal(orderId, result.OrderId);
        Assert.Equal("paid", result.Status);
        Assert.Equal(1, await StockAsync(db, productId));
    }

    [PaymentPostgresFact]
    public async Task Payment_ForAnotherBuyersOrderDoesNotChangeIt()
    {
        var (_, productId, orderId) = await CreateOrderAsync(stock: 2, quantity: 1);
        await using var db = fixture.CreateContext();

        var result = await new OrderService(db).PaymentAsync(orderId, Guid.NewGuid());

        Assert.Null(result);
        Assert.Equal(2, await StockAsync(db, productId));
        Assert.Equal(OrderStatus.Pending, await StatusAsync(db, orderId));
    }

    [PaymentPostgresFact]
    public async Task Payment_CompletedOrderIsRejectedWithoutChangingStock()
    {
        var (buyerId, productId, orderId) = await CreateOrderAsync(stock: 2, quantity: 1);
        await using var db = fixture.CreateContext();
        await db.Orders.Where(order => order.OrderId == orderId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(order => order.Status, OrderStatus.Completed));

        var exception = await Assert.ThrowsAsync<OrderException>(() =>
            new OrderService(db).PaymentAsync(orderId, buyerId));

        Assert.Equal(409, exception.StatusCode);
        Assert.Equal("ORDER_NOT_PENDING", exception.Code);
        Assert.Equal(2, await StockAsync(db, productId));
        Assert.Equal(OrderStatus.Completed, await StatusAsync(db, orderId));
    }

    [PaymentPostgresFact]
    public async Task OrderEndpoint_AuthenticatesBuyerAndReturnsPaymentResult()
    {
        var (buyerId, productId, orderId) = await CreateOrderAsync(stock: 2, quantity: 1);
        await using var db = fixture.CreateContext();
        var sellerId = await db.Products.Where(product => product.ProductId == productId)
            .Select(product => product.SellerId).SingleAsync();
        var secondProduct = new Product
        {
            Name = "Second",
            Price = 7.5m,
            StockQuantity = 3,
            SellerId = sellerId,
            Status = ProductStatus.Published
        };
        db.Products.Add(secondProduct);
        await db.SaveChangesAsync();
        var subject = await db.Users.Where(user => user.UserId == buyerId)
            .Select(user => user.ExternalIdentityId).SingleAsync();
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(OrdersController).Assembly.FullName,
            EnvironmentName = "Development"
        });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddControllers();
        builder.Services.AddScoped(_ => fixture.CreateContext());
        builder.Services.AddScoped<IUserRepository, UserRepository>();
        builder.Services.AddScoped<ICallerResolver, CallerResolver>();
        builder.Services.AddScoped<IOrderService, OrderService>();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddAuthentication("Test")
            .AddScheme<AuthenticationSchemeOptions, PaymentTestAuthenticationHandler>("Test", _ => { });
        builder.Services.AddAuthorization();
        builder.Services.AddSingleton<IAuthorizationPolicyProvider, RolePolicyProvider>();
        builder.Services.AddScoped<IAuthorizationHandler, RoleAuthorizationHandler>();
        builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, WebApiAuthorizationResultHandler>();

        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        using var client = new HttpClient { BaseAddress = new Uri(address) };
        var path = $"/api/v1/orders/{orderId}/simulate-payment";
        using var removedRoute = await client.PostAsync(path, null);
        Assert.Equal(HttpStatusCode.NotFound, removedRoute.StatusCode);

        var firstItem = new CreateOrderItemRequestDto { ProductId = productId, Quantity = 2 };
        var secondItem = new CreateOrderItemRequestDto { ProductId = secondProduct.ProductId, Quantity = 1 };
        var request = new CreateOrderRequestDto { Items = [firstItem, secondItem] };
        using var unauthenticated = await client.PostAsJsonAsync("/api/v1/orders", request);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);

        client.DefaultRequestHeaders.Add("X-Test-Sub", subject);
        using var authenticatedRemovedRoute = await client.PostAsync(path, null);
        Assert.Equal(HttpStatusCode.NotFound, authenticatedRemovedRoute.StatusCode);
        client.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
        using var created = await client.PostAsJsonAsync("/api/v1/orders", request);
        var purchase = await created.Content.ReadFromJsonAsync<OrderResponseDto>();
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.NotNull(created.Headers.Location);
        Assert.NotNull(purchase);
        Assert.Equal("paid", purchase.Status);
        Assert.Equal(27.5m, purchase.TotalAmount);
        Assert.Equal("USD", purchase.Currency);
        Assert.Equal(2, purchase.Items.Count);
        Assert.Contains(purchase.Items, item => item.ProductId == productId && item.ProductName == "Original" && item.UnitPrice == 10m);
        Assert.Contains(purchase.Items, item => item.ProductId == secondProduct.ProductId && item.ProductName == "Second" && item.UnitPrice == 7.5m);
        Assert.Equal(0, await StockAsync(db, productId));
        Assert.Equal(2, await StockAsync(db, secondProduct.ProductId));

        using var retry = await client.PostAsJsonAsync("/api/v1/orders",
            new CreateOrderRequestDto { Items = [secondItem, firstItem] });
        var retriedPurchase = await retry.Content.ReadFromJsonAsync<OrderResponseDto>();
        Assert.Equal(HttpStatusCode.Created, retry.StatusCode);
        Assert.Equal(purchase.OrderId, retriedPurchase!.OrderId);
        Assert.Equal("paid", retriedPurchase.Status);
        Assert.Equal(0, await StockAsync(db, productId));
        Assert.Equal(2, await StockAsync(db, secondProduct.ProductId));

        using var conflict = await client.PostAsJsonAsync("/api/v1/orders",
            new CreateOrderRequestDto { Items = [firstItem] });
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);

        client.DefaultRequestHeaders.Remove("Idempotency-Key");
        client.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
        using var noStock = await client.PostAsJsonAsync("/api/v1/orders", request);
        var error = await noStock.Content.ReadFromJsonAsync<OrderErrorDto>();
        Assert.Equal(HttpStatusCode.Conflict, noStock.StatusCode);
        Assert.Equal("INSUFFICIENT_STOCK", error!.Code);
        Assert.Equal(productId, error.ProductId);
        Assert.Equal(0, error.AvailableQuantity);
        Assert.Equal(0, await StockAsync(db, productId));
        Assert.Equal(2, await StockAsync(db, secondProduct.ProductId));
        var rejectedKey = client.DefaultRequestHeaders.GetValues("Idempotency-Key").Single();
        Assert.False(await db.Orders.AnyAsync(order => order.IdempotencyKey == rejectedKey));
        await app.StopAsync();
    }

    [PaymentPostgresFact]
    public async Task Payment_AnyInsufficientItemRejectsWithoutPartialDeduction()
    {
        var (buyerId, productId, orderId) = await CreateOrderAsync(stock: 2, quantity: 1);
        await using var db = fixture.CreateContext();
        var sellerId = await db.Products.Where(product => product.ProductId == productId)
            .Select(product => product.SellerId).SingleAsync();
        var secondProduct = new Product
        {
            Name = "Unavailable",
            Price = 10m,
            StockQuantity = 0,
            SellerId = sellerId,
            Status = ProductStatus.Published
        };
        db.Products.Add(secondProduct);
        await db.SaveChangesAsync();
        db.OrderItems.Add(new OrderItem
        {
            OrderId = orderId,
            ProductId = secondProduct.ProductId,
            ProductName = secondProduct.Name,
            SellerId = sellerId,
            Quantity = 1,
            UnitPrice = 10m,
            Currency = "USD"
        });
        await db.SaveChangesAsync();

        var error = await Assert.ThrowsAsync<OrderException>(() =>
            new OrderService(db).PaymentAsync(orderId, buyerId));

        Assert.Equal(409, error.StatusCode);
        Assert.Equal(0, error.AvailableQuantity);
        Assert.Equal(OrderStatus.Pending, await StatusAsync(db, orderId));
        Assert.Equal(2, await StockAsync(db, productId));
        Assert.Equal(0, await StockAsync(db, secondProduct.ProductId));
    }

    private static async Task<string> PurchaseOutcomeAsync(Func<Task<OrderResponseDto?>> purchase)
    {
        try
        {
            return (await purchase())!.Status;
        }
        catch (OrderException error)
        {
            Assert.Equal(409, error.StatusCode);
            Assert.Equal("INSUFFICIENT_STOCK", error.Code);
            Assert.Equal(0, error.AvailableQuantity);
            return "conflict";
        }
    }

    [PaymentPostgresFact]
    public async Task Payment_RevalidatesPublicationAndOwnerBeforeDeducting()
    {
        // Arrange
        var (buyerId, productId, orderId) = await CreateOrderAsync(stock: 2, quantity: 1);
        await using var db = fixture.CreateContext();
        await db.Products.Where(product => product.ProductId == productId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(product => product.Status, ProductStatus.Withdrawn));

        // Act
        var unpublished = await Assert.ThrowsAsync<OrderException>(() =>
            new OrderService(db).PaymentAsync(orderId, buyerId));

        // Assert
        Assert.Equal(404, unpublished.StatusCode);
        Assert.Equal(2, await StockAsync(db, productId));
        Assert.Equal(OrderStatus.Pending, await StatusAsync(db, orderId));

        await db.Products.Where(product => product.ProductId == productId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(product => product.Status, ProductStatus.Published));
        var sellerId = await db.Products.Where(product => product.ProductId == productId)
            .Select(product => product.SellerId).SingleAsync();
        await db.SellerProfiles.Where(seller => seller.SellerId == sellerId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(seller => seller.UserId, buyerId));
        var ownProduct = await Assert.ThrowsAsync<OrderException>(() =>
            new OrderService(db).PaymentAsync(orderId, buyerId));
        Assert.Equal("OWN_PRODUCT_PURCHASE", ownProduct.Code);
        Assert.Equal(2, await StockAsync(db, productId));
    }

    private async Task<(Guid BuyerId, int ProductId, int OrderId)> CreateOrderAsync(
        int stock,
        int quantity)
    {
        await using var db = fixture.CreateContext();
        var buyer = new User
        {
            UserId = Guid.NewGuid(),
            ExternalIdentityId = Guid.NewGuid().ToString(),
            DisplayName = "Buyer"
        };
        var sellerUser = new User
        {
            UserId = Guid.NewGuid(),
            ExternalIdentityId = Guid.NewGuid().ToString(),
            DisplayName = "Seller"
        };
        var seller = new SellerProfile
        {
            SellerId = Guid.NewGuid(),
            UserId = sellerUser.UserId,
            User = sellerUser,
            Status = SellerStatus.Approved,
            Title = "Store",
            PhoneNumber = "123456789"
        };
        var product = new Product
        {
            Name = "Original",
            Price = 10m,
            StockQuantity = stock,
            Seller = seller,
            SellerId = seller.SellerId,
            Status = ProductStatus.Published
        };
        db.Users.Add(buyer);
        db.Products.Add(product);
        await db.SaveChangesAsync();
        var order = await new OrderService(db).CreateAsync(
            buyer.UserId,
            Guid.NewGuid().ToString(),
            new CreateOrderRequestDto { ProductId = product.ProductId, Quantity = quantity });
        return (buyer.UserId, product.ProductId, order.OrderId);
    }

    private static Task<int> StockAsync(ApplicationDbContext db, int productId) =>
        db.Products.AsNoTracking().Where(product => product.ProductId == productId)
            .Select(product => product.StockQuantity).SingleAsync();

    private static Task<OrderStatus> StatusAsync(ApplicationDbContext db, int orderId) =>
        db.Orders.AsNoTracking().Where(order => order.OrderId == orderId)
            .Select(order => order.Status).SingleAsync();

    private sealed class OrderCreationBarrier(int participants) : SaveChangesInterceptor
    {
        private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _arrived;

        public override async ValueTask<int> SavedChangesAsync(
            SaveChangesCompletedEventData eventData,
            int result,
            CancellationToken cancellationToken = default)
        {
            // All requests must read the published product and insert their order
            // before any request is allowed to consume the last unit.
            if (Interlocked.Increment(ref _arrived) == participants)
            {
                _ready.SetResult();
            }

            await _ready.Task.WaitAsync(TimeSpan.FromSeconds(60), cancellationToken);
            return result;
        }
    }

    private sealed class PaymentFailureInterceptor(bool failOnSecondProduct) : DbCommandInterceptor
    {
        public int SuccessfulStockUpdates { get; private set; }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            var isProductUpdate = command.CommandText.StartsWith("UPDATE \"Products\"", StringComparison.Ordinal);
            var isOrderUpdate = command.CommandText.StartsWith("UPDATE \"Orders\"", StringComparison.Ordinal);
            if ((failOnSecondProduct && isProductUpdate && SuccessfulStockUpdates == 1)
                || (!failOnSecondProduct && isOrderUpdate))
            {
                throw new InvalidOperationException("Injected payment failure.");
            }

            return ValueTask.FromResult(result);
        }

        public override ValueTask<int> NonQueryExecutedAsync(
            DbCommand command,
            CommandExecutedEventData eventData,
            int result,
            CancellationToken cancellationToken = default)
        {
            if (command.CommandText.StartsWith("UPDATE \"Products\"", StringComparison.Ordinal))
            {
                SuccessfulStockUpdates++;
            }

            return ValueTask.FromResult(result);
        }
    }

    private sealed class RecordingStockNotifier(Func<Task>? onNotification = null) : IProductStockNotifier
    {
        public List<(int ProductId, int StockQuantity, ProductStatus Status)> Updates { get; } = [];

        public async Task NotifyStockUpdatedAsync(
            int productId,
            int stockQuantity,
            ProductStatus status,
            CancellationToken cancellationToken = default)
        {
            if (onNotification is not null)
            {
                await onNotification();
            }

            Updates.Add((productId, stockQuantity, status));
        }
    }

    private sealed class PaymentTestAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var subject = Request.Headers["X-Test-Sub"].FirstOrDefault();
            if (string.IsNullOrWhiteSpace(subject))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var identity = new ClaimsIdentity([new Claim("sub", subject)], Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(
                new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }
}
