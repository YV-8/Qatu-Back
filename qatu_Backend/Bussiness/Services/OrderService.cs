using Microsoft.EntityFrameworkCore;
using Npgsql;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Bussiness.Services;

public sealed class OrderException : Exception
{
    public int StatusCode { get; }
    public string Code { get; }

    public OrderException(int statusCode, string code, string message)
        : base(message)
    {
        StatusCode = statusCode;
        Code = code;
    }
}

public sealed class OrderService : IOrderService
{
    private const int MaxIdempotencyKeyLength = 128;
    private const string IdempotencyIndexName = "UX_Orders_BuyerId_IdempotencyKey";

    private readonly ApplicationDbContext _db;

    public OrderService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<OrderResponseDto> CreateAsync(
        Guid buyerId,
        string? idempotencyKey,
        CreateOrderRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            throw new OrderException(
                StatusCodes.Status400BadRequest,
                "IDEMPOTENCY_KEY_REQUIRED",
                "The Idempotency-Key header is required.");
        }

        if (idempotencyKey.Length > MaxIdempotencyKeyLength)
        {
            throw new OrderException(
                StatusCodes.Status400BadRequest,
                "IDEMPOTENCY_KEY_TOO_LONG",
                $"The Idempotency-Key header cannot exceed {MaxIdempotencyKeyLength} characters.");
        }

        if (request.ProductId <= 0 || request.Quantity <= 0)
        {
            throw new OrderException(
                StatusCodes.Status400BadRequest,
                "INVALID_ORDER",
                "ProductId and quantity must be greater than zero.");
        }

        var existingOrder = await FindByIdempotencyKeyAsync(
            buyerId,
            idempotencyKey,
            cancellationToken);
        if (existingOrder is not null)
        {
            return ReturnExistingOrConflict(existingOrder, request);
        }

        var product = await _db.Products
            .AsNoTracking()
            .Include(candidate => candidate.Seller)
            .FirstOrDefaultAsync(
                candidate => candidate.ProductId == request.ProductId
                    && candidate.Status == ProductStatus.Published
                    && candidate.Seller.Status == SellerStatus.Approved,
                cancellationToken);

        if (product is null)
        {
            throw new OrderException(
                StatusCodes.Status404NotFound,
                "PRODUCT_NOT_FOUND",
                "The published product does not exist.");
        }

        var now = DateTime.UtcNow;
        var order = new Order
        {
            BuyerId = buyerId,
            Status = OrderStatus.Pending,
            TotalAmount = product.Price * request.Quantity,
            Currency = product.Currency,
            IdempotencyKey = idempotencyKey,
            CreatedAt = now,
            UpdatedAt = now,
            Items =
            [
                new OrderItem
                {
                    ProductId = product.ProductId,
                    ProductName = product.Name,
                    SellerId = product.SellerId,
                    Quantity = request.Quantity,
                    UnitPrice = product.Price,
                    Currency = product.Currency
                }
            ]
        };

        _db.Orders.Add(order);
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsIdempotencyConflict(exception))
        {
            _db.ChangeTracker.Clear();
            existingOrder = await FindByIdempotencyKeyAsync(
                buyerId,
                idempotencyKey,
                cancellationToken);

            if (existingOrder is null)
            {
                throw;
            }

            return ReturnExistingOrConflict(existingOrder, request);
        }

        return ToResponse(order);
    }

    public async Task<OrderResponseDto> CreateAndPayAsync(
        Guid buyerId,
        string? idempotencyKey,
        CreateOrderRequestDto request,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        var created = await CreateAsync(buyerId, idempotencyKey, request, cancellationToken);
        var order = await ProcessPaymentAsync(
            created.OrderId, buyerId, returnCompleted: true, cancellationToken)
            ?? throw new InvalidOperationException($"Created order {created.OrderId} could not be found.");
        await transaction.CommitAsync(cancellationToken);
        return order;
    }

    public async Task<OrderResponseDto?> GetByIdAsync(
        int orderId,
        Guid buyerId,
        CancellationToken cancellationToken = default)
    {
        var order = await _db.Orders
            .AsNoTracking()
            .Include(candidate => candidate.Items)
            .FirstOrDefaultAsync(
                candidate => candidate.OrderId == orderId && candidate.BuyerId == buyerId,
                cancellationToken);

        return order is null ? null : ToResponse(order);
    }

    public async Task<OrderResponseDto?> PaymentAsync(
        int orderId,
        Guid buyerId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        var order = await ProcessPaymentAsync(
            orderId, buyerId, returnCompleted: false, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return order;
    }

    private async Task<OrderResponseDto?> ProcessPaymentAsync(
        int orderId,
        Guid buyerId,
        bool returnCompleted,
        CancellationToken cancellationToken)
    {
        var orders = await _db.Orders
            .FromSqlInterpolated($"""
                SELECT * FROM "Orders"
                WHERE "OrderId" = {orderId} AND "BuyerId" = {buyerId}
                FOR UPDATE
                """)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
        var order = orders.SingleOrDefault();
        if (order is null)
        {
            return null;
        }

        order.Items = await _db.OrderItems
            .AsNoTracking()
            .Where(item => item.OrderId == orderId)
            .ToListAsync(cancellationToken);

        if (order.Status is OrderStatus.Paid or OrderStatus.Cancelled
            || (returnCompleted && order.Status == OrderStatus.Completed))
        {
            return ToResponse(order);
        }

        if (order.Status != OrderStatus.Pending)
        {
            throw new OrderException(
                StatusCodes.Status409Conflict,
                "ORDER_NOT_PENDING",
                "Only pending orders can be processed.");
        }

        var quantities = order.Items
            .GroupBy(item => item.ProductId)
            .OrderBy(group => group.Key)
            .Select(group => new
            {
                ProductId = group.Key,
                Quantity = group.Sum(item => (long)item.Quantity)
            })
            .ToList();

        if (quantities.Count == 0)
        {
            throw new InvalidOperationException($"Order {orderId} has no items.");
        }

        var sufficientStock = true;
        foreach (var item in quantities)
        {
            // NO KEY UPDATE is compatible with order-item foreign key locks.
            var products = await _db.Products
                .FromSqlInterpolated($"""
                    SELECT * FROM "Products"
                    WHERE "ProductId" = {item.ProductId}
                    FOR NO KEY UPDATE
                    """)
                .AsNoTracking()
                .ToListAsync(cancellationToken);
            var product = products.SingleOrDefault()
                ?? throw new InvalidOperationException(
                    $"Order {orderId} references a missing product {item.ProductId}.");

            if (product.StockQuantity < item.Quantity)
            {
                sufficientStock = false;
            }
        }

        if (sufficientStock)
        {
            foreach (var item in quantities)
            {
                var quantity = checked((int)item.Quantity);
                await _db.Products
                    .Where(product => product.ProductId == item.ProductId)
                    .ExecuteUpdateAsync(
                        setters => setters.SetProperty(
                            product => product.StockQuantity,
                            product => product.StockQuantity - quantity),
                        cancellationToken);
            }
        }

        var status = sufficientStock ? OrderStatus.Paid : OrderStatus.Cancelled;
        var now = DateTime.UtcNow;
        await _db.Orders
            .Where(candidate => candidate.OrderId == orderId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(candidate => candidate.Status, status)
                    .SetProperty(candidate => candidate.UpdatedAt, now),
                cancellationToken);
        order.Status = status;
        order.UpdatedAt = now;
        return ToResponse(order);
    }

    private Task<Order?> FindByIdempotencyKeyAsync(
        Guid buyerId,
        string idempotencyKey,
        CancellationToken cancellationToken) =>
        _db.Orders
            .AsNoTracking()
            .Include(order => order.Items)
            .FirstOrDefaultAsync(
                order => order.BuyerId == buyerId && order.IdempotencyKey == idempotencyKey,
                cancellationToken);

    private static OrderResponseDto ReturnExistingOrConflict(
        Order order,
        CreateOrderRequestDto request)
    {
        var item = order.Items.SingleOrDefault();
        if (item is null
            || item.ProductId != request.ProductId
            || item.Quantity != request.Quantity)
        {
            throw new OrderException(
                StatusCodes.Status409Conflict,
                "IDEMPOTENCY_KEY_REUSED",
                "This Idempotency-Key was already used with a different order request.");
        }

        return ToResponse(order);
    }

    private static OrderResponseDto ToResponse(Order order) =>
        new(
            order.OrderId,
            order.Status.ToString().ToLowerInvariant(),
            order.TotalAmount,
            order.Currency,
            order.Items
                .OrderBy(item => item.OrderItemId)
                .Select(item => new OrderItemResponseDto(
                    item.ProductId,
                    item.ProductName,
                    item.Quantity,
                    item.UnitPrice,
                    item.Currency))
                .ToArray(),
            new DateTimeOffset(DateTime.SpecifyKind(order.CreatedAt, DateTimeKind.Utc)));

    private static bool IsIdempotencyConflict(DbUpdateException exception) =>
        exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: IdempotencyIndexName
        };
}
