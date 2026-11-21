using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.Bussiness.Services;
using qatu_Backend.DataAccess.Repositories;

namespace qatu_Backend.Api.Controllers;

[ApiController]
[Route("api/v1/me")]
[Authorize]
public sealed class CurrentUserController : ControllerBase
{
    private readonly ICurrentUserService _currentUserService;

    public CurrentUserController(
        ApplicationDbContext db,
        ICurrentUserService? currentUserService = null)
    {
        _currentUserService = currentUserService ?? new CurrentUserService(db);
    }

    [HttpGet]
    [ProducesResponseType(typeof(CurrentUserProfileDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetCurrentUserProfile(CancellationToken cancellationToken)
    {
        var sub = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(sub))
        {
            return Unauthorized(new ApiErrorDto(
                "TOKEN_INVALID",
                "Authentication token is missing subject claim."));
        }

        var profile = await _currentUserService.GetProfileAsync(
            sub,
            User.FindFirst("email")?.Value,
            cancellationToken);

        return Ok(profile);
    }
}

