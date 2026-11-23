using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Bussiness.Interfaces;

public interface IProductStockNotifier
{
    Task NotifyStockUpdatedAsync(
        int productId,
        int stockQuantity,
        ProductStatus status,
        CancellationToken cancellationToken = default);
}

