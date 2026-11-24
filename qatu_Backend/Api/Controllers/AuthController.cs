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

        var user = await GetOrCreateUserAsync(
            grant.UserId,
            grant.Email,
            grant.Name,
            cancellationToken);

        return Ok(new LoginResponseDto
        {
            Token = grant.AccessToken,
            User = ToUserDto(user, grant.Email)
        });
    }

    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicyNames.AuthRegister)]
    [ProducesResponseType(typeof(RegisterResponseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(AuthErrorEnvelope), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Register(
        RegisterRequestDto request,
        CancellationToken cancellationToken)
    {
        SupabaseSignUpResult signUp;

        try
        {
            signUp = await supabase.SignUpAsync(
                request.Email,
                request.Password,
                request.Name,
                cancellationToken);
        }
        catch (SupabaseAuthException exception) when (
            exception.Code == "EMAIL_ALREADY_EXISTS")
        {
            return Conflict(new ApiErrorDto(exception.Code, exception.Message));
        }
        catch (SupabaseAuthException exception) when (
            exception.Code == "SIGNUP_REJECTED")
        {
            return BadRequest(new ApiErrorDto(exception.Code, exception.Message));
        }
        catch (SupabaseAuthException exception) when (
            exception.Code == "SUPABASE_AUTH_UNAVAILABLE")
        {
            return StatusCode(
                StatusCodes.Status502BadGateway,
                new ApiErrorDto("AUTH_PROVIDER_UNAVAILABLE", exception.Message));
        }

        if (string.IsNullOrWhiteSpace(signUp.AccessToken))
        {
            return StatusCode(StatusCodes.Status201Created, new RegisterResponseDto
            {
                RequiresEmailConfirmation = true
            });
        }

        var user = await GetOrCreateUserAsync(
            signUp.UserId,
            signUp.Email,
            signUp.Name,
            cancellationToken);

        return StatusCode(StatusCodes.Status201Created, new RegisterResponseDto
        {
            RequiresEmailConfirmation = false,
            Token = signUp.AccessToken,
            User = ToUserDto(user, signUp.Email)
        });
    }

    private async Task<User> GetOrCreateUserAsync(
        string externalIdentityId,
        string? email,
        string? name,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.FirstOrDefaultAsync(
            u => u.ExternalIdentityId == externalIdentityId,
            cancellationToken);

        if (user is null)
        {
            user = new User
            {
                UserId = Guid.NewGuid(),
                ExternalIdentityId = externalIdentityId,
                DisplayName = ResolveDisplayName(name, email),
                Role = UserRole.Buyer,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };
            db.Users.Add(user);
            await db.SaveChangesAsync(cancellationToken);
        }

        return user;
    }

    private static UserDto ToUserDto(User user, string? email) =>
        new()
        {
            Id = user.UserId,
            Name = user.DisplayName,
            Role = user.Role.ToString().ToLowerInvariant(),
            Email = email,
            CreatedAt = user.CreatedAt
        };

    private static string ResolveDisplayName(string? name, string? email)
    {
        if (!string.IsNullOrWhiteSpace(name))
        {
            return name;
        }

        if (!string.IsNullOrWhiteSpace(email))
        {
            return email.Split('@')[0];
        }

        return "Usuario";
    }
}
