using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using qatu_Backend.Api.Security;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Api.Controllers;

[ApiController]
[Route("api/v1/dashboard")]
[AuthorizeRoles(AppRole.Admin)]
public sealed class DashboardController(ApplicationDbContext db) : ControllerBase
{
    [HttpGet("stats")]
    [ProducesResponseType(typeof(DashboardStatsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetStats(CancellationToken cancellationToken)
    {
        var buyers = await db.Users.CountAsync(
            user => user.Role == UserRole.Buyer,
            cancellationToken);
        var sellers = await db.Users.CountAsync(
            user => user.Role == UserRole.Seller,
            cancellationToken);
        var clients = await db.Users.CountAsync(cancellationToken);
        var products = await db.Products.CountAsync(cancellationToken);

        return Ok(new DashboardStatsDto
        {
            Buyers = buyers,
            Sellers = sellers,
            Products = products,
            Clients = clients
        });
    }
}
