using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.Bussiness.Services;

namespace qatu_Backend.Api.Security;

public sealed class ClaimsSellerProvider : ICurrentSellerProvider
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public ClaimsSellerProvider(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public Guid GetSellerId()
    {
        var httpContext = _httpContextAccessor.HttpContext;

        if (httpContext is not null
            && httpContext.Items.TryGetValue(CallerResolver.HttpContextItemKey, out var value)
            && value is CallerResolution { Caller.SellerId: { } sellerId })
        {
            return sellerId;
        }

        throw new SellerUnavailableException(
            "FORBIDDEN_ROLE",
            "The authenticated account does not have a seller workspace.");
    }
}
