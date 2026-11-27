using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;

namespace qatu_Backend.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/v1/sellers")]
public sealed class SellersController(IPublicSellerService sellerService) : ControllerBase
{
    [HttpGet("{sellerId:guid}")]
    [ProducesResponseType(typeof(PublicSellerProfileDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PublicSellerProfileDto>> GetProfile(
        Guid sellerId,
        CancellationToken cancellationToken)
    {
        var profile = await sellerService.GetAsync(sellerId, cancellationToken);
        if (profile is null)
        {
            return NotFound(new ApiErrorDto("SELLER_NOT_FOUND", "Seller not found."));
        }

        return Ok(profile);
    }
}
