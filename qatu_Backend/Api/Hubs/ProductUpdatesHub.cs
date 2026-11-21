using Microsoft.AspNetCore.SignalR;

namespace qatu_Backend.Api.Hubs;

public sealed class ProductUpdatesHub : Hub
{
    public Task JoinProduct(int productId) =>
        Groups.AddToGroupAsync(Context.ConnectionId, ProductGroup(productId));

    public Task LeaveProduct(int productId) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, ProductGroup(productId));

    public static string ProductGroup(int productId) => $"product:{productId}";
}

