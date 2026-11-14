using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using qatu_Backend.Api.Security;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Api.Controllers;

[ApiController]
[Route("api/v1/users")]
[AuthorizeRoles(AppRole.Admin)]
public sealed class UsersController(ApplicationDbContext db) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(UserPageDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> List(
        [FromQuery] string? role,
        [FromQuery] string? q,
        [FromQuery] int page = 1,
        [FromQuery] int limit = 20,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        limit = Math.Clamp(limit, 1, 100);

        IQueryable<User> query = db.Users.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(role))
        {
            if (!TryParseRole(role, out var parsedRole))
            {
                return BadRequest(new ApiErrorDto(
                    "INVALID_ROLE",
                    "Role must be buyer, seller or admin."));
            }

            query = query.Where(user => user.Role == parsedRole);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLower();
            query = query.Where(user => user.DisplayName.ToLower().Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);

        var rows = await query
            .OrderBy(user => user.DisplayName)
            .Skip((page - 1) * limit)
            .Take(limit)
            .Select(user => new
            {
                user.UserId,
                user.DisplayName,
                user.Role,
                user.CreatedAt
            })
            .ToListAsync(cancellationToken);

        var data = rows.Select(row => new UserDto
        {
            Id = row.UserId,
            Name = row.DisplayName,
            Role = row.Role.ToString().ToLowerInvariant(),
            CreatedAt = row.CreatedAt
        }).ToList();

        return Ok(new UserPageDto
        {
            Data = data,
            Meta = new PaginationMetaDto
            {
                Page = page,
                Limit = limit,
                Total = total
            }
        });
    }

    [HttpGet("{userId:guid}")]
    [ProducesResponseType(typeof(UserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetUser(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var user = await db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.UserId == userId, cancellationToken);

        if (user is null)
        {
            return NotFound(new ApiErrorDto(
                "USER_NOT_FOUND",
                "The user does not exist."));
        }

        return Ok(Map(user));
    }

    [HttpPatch("{userId:guid}")]
    [ProducesResponseType(typeof(UserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateUser(
        Guid userId,
        UpdateUserRequestDto request,
        CancellationToken cancellationToken)
    {
        var user = await db.Users
            .FirstOrDefaultAsync(u => u.UserId == userId, cancellationToken);

        if (user is null)
        {
            return NotFound(new ApiErrorDto(
                "USER_NOT_FOUND",
                "The user does not exist."));
        }

        if (!string.IsNullOrWhiteSpace(request.Role))
        {
            if (!TryParseRole(request.Role, out var parsedRole))
            {
                return BadRequest(new ApiErrorDto(
                    "INVALID_ROLE",
                    "Role must be buyer, seller or admin."));
            }

            user.Role = parsedRole;
        }

        if (!string.IsNullOrWhiteSpace(request.Name))
        {
            user.DisplayName = request.Name.Trim();
        }

        await db.SaveChangesAsync(cancellationToken);

        return Ok(Map(user));
    }

    private static bool TryParseRole(string value, out UserRole role) =>
        Enum.TryParse(value, ignoreCase: true, out role) && Enum.IsDefined(role);

    private static UserDto Map(User user) => new()
    {
        Id = user.UserId,
        Name = user.DisplayName,
        Role = user.Role.ToString().ToLowerInvariant(),
        CreatedAt = user.CreatedAt
    };
}
