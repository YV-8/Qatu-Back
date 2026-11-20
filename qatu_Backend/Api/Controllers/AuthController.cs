using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.Api.Security;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(
    ApplicationDbContext db,
    ISupabaseAuthClient supabase) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicyNames.AuthLogin)]
    [ProducesResponseType(typeof(LoginResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(AuthErrorEnvelope), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Login(
        LoginRequestDto request,
        CancellationToken cancellationToken)
    {
        SupabasePasswordGrant grant;

        try
        {
            grant = await supabase.RequestPasswordGrantAsync(
                request.Email,
                request.Password,
                cancellationToken);
        }
        catch (SupabaseAuthException exception) when (
            exception.Code == "INVALID_CREDENTIALS")
        {
            return Unauthorized(new ApiErrorDto(
                "INVALID_CREDENTIALS",
                "Email or password is incorrect."));
        }

        var user = await db.Users.FirstOrDefaultAsync(
            u => u.ExternalIdentityId == grant.UserId,
            cancellationToken);

        if (user is null)
        {
            user = new User
            {
                UserId = Guid.NewGuid(),
                ExternalIdentityId = grant.UserId,
                DisplayName = ResolveDisplayName(grant),
                Role = UserRole.Buyer,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };
            db.Users.Add(user);
            await db.SaveChangesAsync(cancellationToken);
        }

        return Ok(new LoginResponseDto
        {
            Token = grant.AccessToken,
            User = new UserDto
            {
                Id = user.UserId,
                Name = user.DisplayName,
                Role = user.Role.ToString().ToLowerInvariant(),
                Email = grant.Email,
                CreatedAt = user.CreatedAt
            }
        });
    }

    private static string ResolveDisplayName(SupabasePasswordGrant grant)
    {
        if (!string.IsNullOrWhiteSpace(grant.Name))
        {
            return grant.Name;
        }

        if (!string.IsNullOrWhiteSpace(grant.Email))
        {
            return grant.Email.Split('@')[0];
        }

        return "Usuario";
    }
}
