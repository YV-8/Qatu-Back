using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using qatu_Backend.Api.Security;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.Bussiness.Services;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Api.Controllers;

[ApiController]
[Route("api/v1/seller/dashboard")]
[AuthorizeRoles(AppRole.Seller)]
public sealed class SellerDashboardController : ControllerBase
{
    private const string SubjectClaimType = "sub";

    private readonly ISellerDashboardService _sellerDashboardService;

    public SellerDashboardController(ISellerDashboardService sellerDashboardService)
    {
        _sellerDashboardService = sellerDashboardService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(SellerDashboardDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<SellerDashboardDto>> GetDashboard(
        CancellationToken cancellationToken)
    {
        var externalIdentityId = User.FindFirstValue(SubjectClaimType);

        if (string.IsNullOrWhiteSpace(externalIdentityId))
        {
            return Unauthorized(new ApiErrorDto(
                "AUTH_SUBJECT_MISSING",
                "The access token does not carry a subject claim."));
        }

        try
        {
            var dashboard = await _sellerDashboardService.GetAsync(
                externalIdentityId,
                cancellationToken);

            return Ok(dashboard);
        }
        catch (SellerWorkspaceDeniedException ex)
        {
            return StatusCode(
                StatusCodes.Status403Forbidden,
                new ApiErrorDto(ex.Code, ex.Message));
        }
    }
}
