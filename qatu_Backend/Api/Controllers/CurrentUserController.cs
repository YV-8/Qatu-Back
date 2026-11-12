using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Api.Controllers;

[ApiController]
[Route("api/v1/me")]
[Authorize]
public sealed class CurrentUserController(ApplicationDbContext db) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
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

        var user = await db.Users.FirstOrDefaultAsync(
            u => u.ExternalIdentityId == sub,
            cancellationToken);

        if (user is null)
        {
            user = new User
            {
                UserId = Guid.NewGuid(),
                ExternalIdentityId = sub,
                DisplayName = User.FindFirst("email")?.Value?.Split('@')[0] ?? "Usuario",
                Role = UserRole.Buyer,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };
            db.Users.Add(user);
            await db.SaveChangesAsync(cancellationToken);
        }

        return Ok(new
        {
            user.UserId,
            user.DisplayName,
            role = user.Role.ToString().ToLowerInvariant()
        });
    }
}

