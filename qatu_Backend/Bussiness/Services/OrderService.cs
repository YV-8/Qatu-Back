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
    public int? ProductId { get; }
    public int? AvailableQuantity { get; }

    public OrderException(int statusCode, string code, string message,
        int? productId = null, int? availableQuantity = null)
        : base(message)
    {
        StatusCode = statusCode;
        Code = code;
        ProductId = productId;
        AvailableQuantity = availableQuantity;
    }
}

public sealed class OrderService : IOrderService
{
    private const int MaxIdempotencyKeyLength = 128;
    private const string IdempotencyIndexName = "UX_Orders_BuyerId_IdempotencyKey";
    private const decimal MaxOrderTotal = 9999999999.99m;

    private readonly ApplicationDbContext _db;
    private readonly IProductStockNotifier? _stockNotifier;

    public OrderService(
        ApplicationDbContext db,
        IProductStockNotifier? stockNotifier = null)
    {
        _db = db;
        _stockNotifier = stockNotifier;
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

        var requestedItems = NormalizeItems(request);

        var existingOrder = await FindByIdempotencyKeyAsync(
            buyerId,
            idempotencyKey,
            cancellationToken);
        if (existingOrder is not null)
        {
            return ReturnExistingOrConflict(existingOrder, requestedItems);
        }

        var productIds = requestedItems.Select(item => item.ProductId).ToArray();
        var products = await _db.Products
            .AsNoTracking()
            .Include(candidate => candidate.Seller)
            .Where(candidate => productIds.Contains(candidate.ProductId))
            .ToDictionaryAsync(candidate => candidate.ProductId, cancellationToken);

        if (products.Count != requestedItems.Count)
        {
            throw new OrderException(
                StatusCodes.Status404NotFound,
                "PRODUCT_NOT_FOUND",
                "One or more published products do not exist.");
        }

        foreach (var item in requestedItems)
        {
            var product = products[item.ProductId];
            ValidatePurchase(product, product.Seller, buyerId, item.Quantity);
        }

        if (products.Values.Any(product => product.Currency != "USD"))
        {
            throw new OrderException(
                StatusCodes.Status409Conflict,
                "UNSUPPORTED_CURRENCY",
                "All product prices must be in USD.");
        }

        decimal totalAmount = 0;
        var orderItems = new List<OrderItem>(requestedItems.Count);
        foreach (var item in requestedItems)
        {
            var product = products[item.ProductId];
            totalAmount += product.Price * item.Quantity;
            if (totalAmount > MaxOrderTotal)
            {
                throw new OrderException(
                    StatusCodes.Status400BadRequest,
                    "ORDER_TOTAL_TOO_LARGE",
                    "The order total exceeds the supported amount.");
            }

            orderItems.Add(new OrderItem
            {
                ProductId = product.ProductId,
                ProductName = product.Name,
                SellerId = product.SellerId,
                Quantity = item.Quantity,
                UnitPrice = product.Price,
                Currency = product.Currency
            });
        }

        var now = DateTime.UtcNow;
        var order = new Order
        {
            BuyerId = buyerId,
            Status = OrderStatus.Pending,
            TotalAmount = totalAmount,
            IdempotencyKey = idempotencyKey,
            CreatedAt = now,
            UpdatedAt = now,
            Items = orderItems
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

            return ReturnExistingOrConflict(existingOrder, requestedItems);
        }

        return ToResponse(order);
    }

    public async Task<OrderResponseDto> CreateAndPayAsync(
        Guid buyerId,
        string? idempotencyKey,
        CreateOrderRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var stockUpdates = new List<(int ProductId, int StockQuantity, ProductStatus Status)>();
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        var created = await CreateAsync(buyerId, idempotencyKey, request, cancellationToken);
        var order = await ProcessPaymentAsync(
            created.OrderId, buyerId, returnCompleted: true, stockUpdates, cancellationToken)
            ?? throw new InvalidOperationException($"Created order {created.OrderId} could not be found.");
        await transaction.CommitAsync(cancellationToken);
        await NotifyStockUpdatesAsync(stockUpdates, cancellationToken);
        return order;
    }

    public async Task<BuyerOrderHistoryResponseDto> GetHistoryAsync(
        Guid buyerId,
        int page = 1,
        int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 100)
        {
            throw new OrderException(
                StatusCodes.Status400BadRequest,
                "INVALID_PAGINATION",
                "Page must be positive and pageSize must be between 1 and 100.");
        }

        var query = _db.Orders.AsNoTracking()
            .Where(order => order.BuyerId == buyerId);
        var totalCount = await query.CountAsync(cancellationToken);
        var offset = ((long)page - 1) * pageSize;
        if (offset >= totalCount)
        {
            return new BuyerOrderHistoryResponseDto([], page, pageSize, totalCount);
        }

        var orders = await query
            .OrderByDescending(order => order.CreatedAt)
            .ThenByDescending(order => order.OrderId)
            .Skip((int)offset)
            .Take(pageSize)
            .Include(order => order.Items)
            .ToListAsync(cancellationToken);

        return new BuyerOrderHistoryResponseDto(
            orders.Select(ToResponse).ToArray(), page, pageSize, totalCount);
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
        var stockUpdates = new List<(int ProductId, int StockQuantity, ProductStatus Status)>();
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        var order = await ProcessPaymentAsync(
            orderId, buyerId, returnCompleted: false, stockUpdates, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await NotifyStockUpdatesAsync(stockUpdates, cancellationToken);
        return order;
    }

    private async Task<OrderResponseDto?> ProcessPaymentAsync(
        int orderId,
        Guid buyerId,
        bool returnCompleted,
        ICollection<(int ProductId, int StockQuantity, ProductStatus Status)> stockUpdates,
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
                ?? throw new OrderException(404, "PRODUCT_NOT_FOUND", "The product does not exist.", item.ProductId);
            var seller = await _db.SellerProfiles.AsNoTracking()
                .SingleAsync(candidate => candidate.SellerId == product.SellerId, cancellationToken);
            ValidatePurchase(product, seller, buyerId, item.Quantity);
        }

        foreach (var item in quantities)
        {
            var quantity = checked((int)item.Quantity);
            var affectedRows = await _db.Products
                .Where(product => product.ProductId == item.ProductId
                    && product.StockQuantity >= quantity)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(
                            product => product.StockQuantity,
                            product => product.StockQuantity - quantity)
                        .SetProperty(
                            product => product.Status,
                            product => product.StockQuantity - quantity <= 0
                                ? ProductStatus.OutOfStock
                                : product.Status),
                    cancellationToken);

            if (affectedRows != 1)
            {
                var available = await _db.Products.AsNoTracking()
                    .Where(product => product.ProductId == item.ProductId)
                    .Select(product => product.StockQuantity)
                    .SingleAsync(cancellationToken);
                throw InsufficientStock(item.ProductId, available);
            }

            if (_stockNotifier is not null)
            {
                var latest = await _db.Products
                    .AsNoTracking()
                    .Where(p => p.ProductId == item.ProductId)
                    .Select(p => new { p.StockQuantity, p.Status })
                    .SingleAsync(cancellationToken);
                stockUpdates.Add((item.ProductId, latest.StockQuantity, latest.Status));
            }
        }

        var status = OrderStatus.Paid;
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

    private static void ValidatePurchase(Product product, SellerProfile seller, Guid buyerId, long quantity)
    {
        if ((product.Status != ProductStatus.Published && product.Status != ProductStatus.OutOfStock)
            || seller.Status != SellerStatus.Approved)
        {
            throw new OrderException(404, "PRODUCT_NOT_FOUND",
                "The product is not available for purchase.", product.ProductId);
        }

        if (seller.UserId == buyerId)
        {
            throw new OrderException(409, "OWN_PRODUCT_PURCHASE",
                "You cannot purchase your own product.", product.ProductId);
        }

        if (product.StockQuantity < quantity || product.Status == ProductStatus.OutOfStock)
        {
            throw InsufficientStock(product.ProductId, product.StockQuantity);
        }
    }

    private static OrderException InsufficientStock(int productId, int availableQuantity) =>
        new(409, "INSUFFICIENT_STOCK", "There is not enough stock to complete the purchase.",
            productId, availableQuantity);

    private async Task NotifyStockUpdatesAsync(
        IEnumerable<(int ProductId, int StockQuantity, ProductStatus Status)> stockUpdates,
        CancellationToken cancellationToken)
    {
        if (_stockNotifier is null)
        {
            return;
        }

        foreach (var update in stockUpdates)
        {
            await _stockNotifier.NotifyStockUpdatedAsync(
                update.ProductId, update.StockQuantity, update.Status, cancellationToken);
        }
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

    private static IReadOnlyList<CreateOrderItemRequestDto> NormalizeItems(
        CreateOrderRequestDto request)
    {
        var hasLegacyFields = request.ProductId.HasValue || request.Quantity.HasValue;
        if (request.Items is not null && hasLegacyFields)
        {
            throw new OrderException(
                StatusCodes.Status400BadRequest,
                "INVALID_ORDER",
                "Use either items or the single-product fields, not both.");
        }

        IReadOnlyList<CreateOrderItemRequestDto?> items = request.Items
            ?? (request.ProductId.HasValue && request.Quantity.HasValue
                ? [new CreateOrderItemRequestDto
                    { ProductId = request.ProductId.Value, Quantity = request.Quantity.Value }]
                : []);

        if (items.Count == 0
            || items.Any(item => item is null || item.ProductId <= 0 || item.Quantity <= 0))
        {
            throw new OrderException(
                StatusCodes.Status400BadRequest,
                "INVALID_ORDER",
                "Provide at least one product with a positive productId and quantity.");
        }

        var validItems = items.Select(item => item!).ToArray();
        if (validItems.Select(item => item.ProductId).Distinct().Count() != validItems.Length)
        {
            throw new OrderException(
                StatusCodes.Status400BadRequest,
                "DUPLICATE_PRODUCT",
                "Each product may appear only once in an order.");
        }

        return validItems;
    }

    private static OrderResponseDto ReturnExistingOrConflict(
        Order order,
        IReadOnlyList<CreateOrderItemRequestDto> requestedItems)
    {
        var existingItems = order.Items
            .GroupBy(item => item.ProductId)
            .ToDictionary(group => group.Key, group => group.Sum(item => (long)item.Quantity));
        if (existingItems.Count != requestedItems.Count
            || requestedItems.Any(item =>
                !existingItems.TryGetValue(item.ProductId, out var quantity)
                || quantity != item.Quantity))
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
            "USD",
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
