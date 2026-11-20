using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using qatu_Backend.Api.Security;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Api.Controllers;

[ApiController]
[Route("api/v1/admin/metrics")]
[AuthorizeRoles(AppRole.Admin)]
public sealed class AdminMetricsController(ApplicationDbContext db) : ControllerBase
{
    [HttpGet("users")]
    [ProducesResponseType(typeof(AdminUserMetricsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetUserMetrics(CancellationToken cancellationToken)
    {
        var activeSellers = await db.Users.CountAsync(
            user => user.Role == UserRole.Seller && user.IsActive,
            cancellationToken);
        var registeredUsers = await db.Users.CountAsync(cancellationToken);
        var buyersWithOrders = await db.Orders
            .Select(order => order.BuyerId)
            .Distinct()
            .CountAsync(cancellationToken);

        return Ok(new AdminUserMetricsDto
        {
            ActiveSellers = activeSellers,
            RegisteredUsers = registeredUsers,
            BuyersWithOrders = buyersWithOrders
        });
    }
}
