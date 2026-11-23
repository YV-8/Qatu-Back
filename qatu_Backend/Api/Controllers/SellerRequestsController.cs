using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using qatu_Backend.Api.Security;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.Bussiness.Services;
using qatu_Backend.DataAccess.Repositories;
using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Api.Controllers;

[ApiController]
[Route("api/v1/seller-requests")]
[EnableRateLimiting(RateLimitPolicyNames.SellerRequests)]
public sealed class SellerRequestsController : ControllerBase
{
    private readonly ApplicationDbContext _db;
    private readonly ICallerResolver? _callerResolver;
    private readonly ISellerRequestService? _sellerRequestService;

    public SellerRequestsController(
        ApplicationDbContext db,
        ICallerResolver? callerResolver = null,
        ISellerRequestService? sellerRequestService = null)
    {
        _db = db;
        _callerResolver = callerResolver;
        _sellerRequestService = sellerRequestService;
    }

    [HttpGet("mine")]
    [AuthorizeRoles(AppRole.Buyer)]
    [ProducesResponseType(typeof(SellerRequestDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Mine(CancellationToken cancellationToken)
    {
        if (_callerResolver is null || _sellerRequestService is null)
        {
            throw new InvalidOperationException(
                "Seller request lookup requires authentication and business services.");
        }

        var resolution = await _callerResolver.ResolveAsync(cancellationToken);
        if (resolution.Denial is not null)
        {
            return StatusCode(
                resolution.Denial.StatusCode,
                new ApiErrorDto(resolution.Denial.Code, resolution.Denial.Message));
        }

        var request = await _sellerRequestService.GetMineAsync(
            resolution.Caller!.UserId,
            cancellationToken);

        return request is null
            ? NotFound(new ApiErrorDto(
                "SELLER_REQUEST_NOT_FOUND",
                "The user has no seller requests."))
            : Ok(request);
    }

    [HttpGet]
    [AuthorizeRoles(AppRole.Admin)]
    [ProducesResponseType(typeof(SellerRequestPageDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(AuthErrorEnvelope), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> List(
        [FromQuery] string? status,
        [FromQuery] int page = 1,
        [FromQuery] int limit = 20,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        limit = Math.Clamp(limit, 1, 100);

        IQueryable<SellerRequest> query = _db.SellerRequests
            .AsNoTracking()
            .Include(request => request.User);

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!TryParseStatusFilter(status, out var parsedStatus))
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
                request.Title,
                request.PhoneNumber,
                request.Description,
                request.Status,
                SocialNetworks = request.SocialNetworks.Select(network => new
                {
                    network.Name,
                    network.Url
                }).ToList()
            })
            .ToListAsync(cancellationToken);

        var data = rows.Select(row => new SellerRequestDto
        {
            Id = row.SellerRequestId,
            UserId = row.UserId,
            UserName = row.DisplayName,
            Title = row.Title,
            PhoneNumber = row.PhoneNumber,
            Description = row.Description,
            SocialNetworks = row.SocialNetworks.Select(network => new SellerSocialNetworkDto
            {
                Name = network.Name.ToString(),
                Url = network.Url
            }).ToList(),
            DateRequest = row.CreatedAt,
            Status = row.Status == SellerRequestStatus.Rejected
                ? "DENIED"
                : row.Status.ToString().ToUpperInvariant()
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

    [HttpPost]
    [AuthorizeRoles(AppRole.Buyer)]
    [ProducesResponseType(typeof(SellerRequestDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(AuthErrorEnvelope), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Create(
        CreateSellerRequestDto request,
        CancellationToken cancellationToken)
    {
        if (_callerResolver is null || _sellerRequestService is null)
        {
            throw new InvalidOperationException(
                "Seller request creation requires authentication and business services.");
        }

        var resolution = await _callerResolver.ResolveAsync(cancellationToken);
        if (resolution.Denial is not null)
        {
            return StatusCode(
                resolution.Denial.StatusCode,
                new ApiErrorDto(resolution.Denial.Code, resolution.Denial.Message));
        }

        var caller = resolution.Caller!;
        try
        {
            var result = await _sellerRequestService.CreateAsync(
                caller.UserId,
                caller.DisplayName,
                request.Title!,
                request.PhoneNumber!,
                request.Description!,
                request.SocialNetworks,
                cancellationToken);

            return StatusCode(StatusCodes.Status201Created, result);
        }
        catch (InvalidSellerRequestException ex)
        {
            return UnprocessableEntity(new ApiErrorDto(
                Code: ex.Code,
                Message: ex.Message,
                Details: ex.Details));
        }
        catch (SellerRequestConflictException ex)
        {
            return Conflict(new ApiErrorDto(
            Code: ex.Code,
            Message: ex.Message));
        }
    }

    private static bool TryParseStatusFilter(string value, out SellerRequestStatus status)
    {
        if (string.Equals(value.Trim(), "DENIED", StringComparison.OrdinalIgnoreCase))
        {
            status = SellerRequestStatus.Rejected;
            return true;
        }

        return Enum.TryParse(value.Trim(), ignoreCase: true, out status);
    }
}
