using Microsoft.AspNetCore.Http;
using qatu_Backend.Api.Security;
using qatu_Backend.Bussiness.Services;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.UnitTests.Security;

public sealed class ClaimsSellerProviderTests
{
    [Fact]
    public void GetSellerId_WhenCallerIsAnApprovedSeller_ReturnsSellerId()
    {
        var sellerId = Guid.NewGuid();
        var provider = CreateProvider(
            new CallerResolution(
                new CallerContext(
                    Guid.NewGuid(),
                    "seller",
                    "Seller",
                    new HashSet<AppRole> { AppRole.Buyer, AppRole.Seller },
                    sellerId,
                    SellerStatus.Approved),
                Denial: null));

        Assert.Equal(sellerId, provider.GetSellerId());
    }

    [Fact]
    public void GetSellerId_WhenCallerIsBuyer_ThrowsForbiddenRole()
    {
        var provider = CreateProvider(
            new CallerResolution(
                new CallerContext(
                    Guid.NewGuid(),
                    "buyer",
                    "Buyer",
                    new HashSet<AppRole> { AppRole.Buyer },
                    SellerId: null,
                    SellerStatus: null),
                Denial: null));

        var exception = Assert.Throws<SellerUnavailableException>(
            () => provider.GetSellerId());

        Assert.Equal("FORBIDDEN_ROLE", exception.Code);
    }

    [Fact]
    public void GetSellerId_WhenCallerWasNotResolved_ThrowsForbiddenRole()
    {
        var httpContext = new DefaultHttpContext();
        var provider = new ClaimsSellerProvider(
            new HttpContextAccessor { HttpContext = httpContext });

        var exception = Assert.Throws<SellerUnavailableException>(
            () => provider.GetSellerId());

        Assert.Equal("FORBIDDEN_ROLE", exception.Code);
    }

    private static ClaimsSellerProvider CreateProvider(CallerResolution resolution)
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Items[CallerResolver.HttpContextItemKey] = resolution;

        return new ClaimsSellerProvider(
            new HttpContextAccessor { HttpContext = httpContext });
    }
}
