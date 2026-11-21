using Microsoft.AspNetCore.SignalR;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Api.Hubs;

public sealed class SignalRProductStockNotifier(
    IHubContext<ProductUpdatesHub> hubContext) : IProductStockNotifier
{
    public async Task NotifyStockUpdatedAsync(
        int productId,
        int stockQuantity,
        ProductStatus status,
        CancellationToken cancellationToken = default)
    {
        var payload = new
        {
            productId,
            stockQuantity,
            status = status == ProductStatus.OutOfStock
                ? "out-of-stock"
                : status.ToString().ToLowerInvariant(),
            updatedAt = DateTime.UtcNow
        };

        await Task.WhenAll(
            hubContext.Clients.All.SendAsync("ProductStockUpdated", payload, cancellationToken),
            hubContext.Clients.Group(ProductUpdatesHub.ProductGroup(productId))
                .SendAsync("ProductStockUpdated", payload, cancellationToken));
    }
}

