using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using qatu_Backend.Api.Security;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Api.Controllers;

[ApiController]
[Route("api/v1/seller-requests")]
[AuthorizeRoles(AppRole.Admin)]
public sealed class SellerRequestsController(ApplicationDbContext db) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(SellerRequestPageDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> List(
        [FromQuery] string? status,
        [FromQuery] int page = 1,
        [FromQuery] int limit = 20,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        limit = Math.Clamp(limit, 1, 100);

        IQueryable<Domain.Entities.SellerRequest> query = db.SellerRequests
            .AsNoTracking()
            .Include(request => request.User);

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<SellerRequestStatus>(status, ignoreCase: true, out var parsedStatus))
            {
                return BadRequest(new ApiErrorDto(
                    "INVALID_STATUS_FILTER",
                    "Status must be PENDING, APPROVED or DENIED."));
            }

            query = query.Where(request => request.Status == parsedStatus);
        }

        var total = await query.CountAsync(cancellationToken);

        var rows = await query
            .OrderByDescending(request => request.CreatedAt)
            .Skip((page - 1) * limit)
            .Take(limit)
            .Select(request => new
            {
                request.SellerRequestId,
                request.UserId,
                request.User.DisplayName,
                request.CreatedAt,
                request.Status
            })
            .ToListAsync(cancellationToken);

        var data = rows.Select(row => new SellerRequestDto
        {
            Id = row.SellerRequestId,
            UserId = row.UserId,
            UserName = row.DisplayName,
            DateRequest = row.CreatedAt,
            Status = row.Status.ToString().ToUpperInvariant()
        }).ToList();

        return Ok(new SellerRequestPageDto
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
}
