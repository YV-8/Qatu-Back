using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using qatu_Backend.Api.Controllers;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.Bussiness.Services;

namespace qatu_Backend.UnitTests.Controllers;

public sealed class SellerDashboardControllerTests
{
    private static SellerDashboardController CreateController(
        ISellerDashboardService service,
        ClaimsPrincipal user)
    {
        return new SellerDashboardController(service)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = user }
            }
        };
    }

    private static ClaimsPrincipal TokenWithSubject(string? subject)
    {
        var identity = new ClaimsIdentity(
            authenticationType: "Test",
            nameType: null,
            roleType: null);

        if (subject is not null)
        {
            identity.AddClaim(new Claim("sub", subject));
        }

        return new ClaimsPrincipal(identity);
    }

    [Fact]
    public async Task GetDashboard_WhenTokenCarriesASellerSubject_ReturnsOk()
    {
        var service = new FakeSellerDashboardService();
        var controller = CreateController(service, TokenWithSubject("iam-seller-1"));

        var result = await controller.GetDashboard(CancellationToken.None);

        Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal("iam-seller-1", service.ReceivedExternalIdentityId);
    }

    [Fact]
    public async Task GetDashboard_WhenTokenHasNoSubject_ReturnsUnauthorized()
    {
        var service = new FakeSellerDashboardService();
        var controller = CreateController(service, TokenWithSubject(null));

        var result = Assert.IsType<UnauthorizedObjectResult>(
            (await controller.GetDashboard(CancellationToken.None)).Result);

        var error = Assert.IsType<ApiErrorDto>(result.Value);
        Assert.Equal("AUTH_SUBJECT_MISSING", error.Code);
        Assert.Equal(0, service.CallCount);
    }

    [Theory]
    [InlineData("SELLER_WORKSPACE_NOT_FOUND")]
    [InlineData("SELLER_NOT_APPROVED")]
    public async Task GetDashboard_WhenCallerIsNotAnApprovedSeller_ReturnsForbidden(
        string code)
    {
        var service = new FakeSellerDashboardService
        {
            DenyWithCode = code
        };
        var controller = CreateController(service, TokenWithSubject("iam-buyer-1"));

        var result = Assert.IsType<ObjectResult>(
            (await controller.GetDashboard(CancellationToken.None)).Result);

        Assert.Equal(StatusCodes.Status403Forbidden, result.StatusCode);
        var error = Assert.IsType<ApiErrorDto>(result.Value);
        Assert.Equal(code, error.Code);
    }

    private sealed class FakeSellerDashboardService : ISellerDashboardService
    {
        public string? DenyWithCode { get; init; }

        public string? ReceivedExternalIdentityId { get; private set; }
        public int CallCount { get; private set; }

        public Task<SellerDashboardDto> GetAsync(
            string externalIdentityId,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            ReceivedExternalIdentityId = externalIdentityId;

            if (DenyWithCode is not null)
            {
                throw new SellerWorkspaceDeniedException(DenyWithCode, "denied");
            }

            return Task.FromResult(new SellerDashboardDto
            {
                Store = new StoreSummaryDto
                {
                    Id = Guid.NewGuid(),
                    Name = "Tienda Qatu"
                },
                ProductCounts = new ProductCountsDto(),
                LowStock = Array.Empty<LowStockProductDto>(),
                OutOfStock = Array.Empty<OutOfStockProductDto>()
            });
        }
    }
}
