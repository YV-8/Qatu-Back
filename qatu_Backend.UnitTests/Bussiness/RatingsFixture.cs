using Microsoft.EntityFrameworkCore;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.UnitTests.Bussiness;

internal sealed class RatingsFixture
{
    public const string BuyerSubject = "ratings-buyer";
    public const string OtherBuyerSubject = "ratings-other-buyer";

    private RatingsFixture(
        ApplicationDbContext database,
        User buyer,
        User otherBuyer,
        SellerProfile seller,
        Product product,
        Order order,
        OrderItem orderItem,
        Order otherOrder,
        OrderItem otherOrderItem)
    {
        Database = database;
        Buyer = buyer;
        OtherBuyer = otherBuyer;
        Seller = seller;
        Product = product;
        Order = order;
        OrderItem = orderItem;
        OtherOrder = otherOrder;
        OtherOrderItem = otherOrderItem;
    }

    public ApplicationDbContext Database { get; }
    public User Buyer { get; }
    public User OtherBuyer { get; }
    public SellerProfile Seller { get; }
    public Product Product { get; }
    public Order Order { get; }
    public OrderItem OrderItem { get; }
    public Order OtherOrder { get; }
    public OrderItem OtherOrderItem { get; }

    public static async Task<RatingsFixture> CreateAsync()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"ratings-{Guid.NewGuid()}")
            .Options;

        var database = new ApplicationDbContext(options);

        var buyer = new User
        {
            UserId = Guid.NewGuid(),
            ExternalIdentityId = BuyerSubject,
            DisplayName = "Ratings Buyer",
            IsActive = true
        };

        var otherBuyer = new User
        {
            UserId = Guid.NewGuid(),
            ExternalIdentityId = OtherBuyerSubject,
            DisplayName = "Other Buyer",
            IsActive = true
        };

        var sellerUser = new User
        {
            UserId = Guid.NewGuid(),
            ExternalIdentityId = "ratings-seller",
            DisplayName = "Ratings Seller",
            Role = UserRole.Seller,
            IsActive = true
        };

        var seller = new SellerProfile
        {
            SellerId = Guid.NewGuid(),
            UserId = sellerUser.UserId,
            Title = "Ratings Seller",
            PhoneNumber = "70000000",
            Status = SellerStatus.Approved,
            User = sellerUser
        };

        var product = new Product
        {
            Name = "Rated product",
            Price = 10m,
            StockQuantity = 5,
            SellerId = seller.SellerId,
            Status = ProductStatus.Published
        };

        database.Users.AddRange(buyer, otherBuyer, sellerUser);
        database.SellerProfiles.Add(seller);
        database.Products.Add(product);
        await database.SaveChangesAsync();

        var order = new Order
        {
            BuyerId = buyer.UserId,
            Status = OrderStatus.Paid,
            TotalAmount = 10m
        };

        var otherOrder = new Order
        {
            BuyerId = otherBuyer.UserId,
            Status = OrderStatus.Paid,
            TotalAmount = 10m
        };

        database.Orders.AddRange(order, otherOrder);
        await database.SaveChangesAsync();

        var orderItem = new OrderItem
        {
            OrderId = order.OrderId,
            ProductId = product.ProductId,
            SellerId = seller.SellerId,
            Quantity = 1,
            UnitPrice = 10m
        };

        var otherOrderItem = new OrderItem
        {
            OrderId = otherOrder.OrderId,
            ProductId = product.ProductId,
            SellerId = seller.SellerId,
            Quantity = 1,
            UnitPrice = 10m
        };

        database.OrderItems.AddRange(orderItem, otherOrderItem);
        await database.SaveChangesAsync();

        return new RatingsFixture(
            database,
            buyer,
            otherBuyer,
            seller,
            product,
            order,
            orderItem,
            otherOrder,
            otherOrderItem);
    }
}
