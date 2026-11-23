using Microsoft.AspNetCore.Mvc;
using qatu_Backend.Api.Security;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.Bussiness.Services;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Api.Controllers;

[ApiController]
[Tags("SellerRequests - Admin")]
[Route("api/v1/admin/seller-requests")]
[AuthorizeRoles(AppRole.Admin)]
public sealed class AdminSellerRequestsController : ControllerBase
{
    private readonly ICallerResolver _callerResolver;
    private readonly ISellerRequestService _sellerRequestService;

    public AdminSellerRequestsController(
        ICallerResolver callerResolver,
        ISellerRequestService sellerRequestService)
    {
        _callerResolver = callerResolver;
        _sellerRequestService = sellerRequestService;
    }

    [HttpGet]
    [EndpointSummary("List seller requests for admin review")]
    [EndpointDescription("Lists seller requests filtered optionally by status (PENDING, APPROVED or DENIED).")]
    [ProducesResponseType(typeof(SellerRequestPageDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> List(
        [FromQuery] string? status = null,
        [FromQuery] int page = 1,
        [FromQuery] int limit = 20,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _sellerRequestService.ListAsync(
                status,
                page,
                limit,
                cancellationToken);
            return Ok(result);
        }
        catch (InvalidSellerRequestException)
        {
            return BadRequest(new ApiErrorDto(
                "INVALID_STATUS_FILTER",
                "Status must be PENDING, APPROVED or DENIED."));
        }
    }

    [HttpGet("{id:int}")]
    [EndpointSummary("Get a seller request detail")]
    [ProducesResponseType(typeof(SellerRequestDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(
        [FromRoute] int id,
        CancellationToken cancellationToken)
    {
        var request = await _sellerRequestService.GetByIdAsync(id, cancellationToken);
        return request is null
            ? NotFound(new ApiErrorDto(
                "SELLER_REQUEST_NOT_FOUND",
                $"Seller request {id} was not found."))
            : Ok(request);
    }

    [HttpPost("{id:int}/approve")]
    [ProducesResponseType(typeof(SellerRequestDecisionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Approve(
        [FromRoute] int id,
        CancellationToken cancellationToken)
    {
        var resolution = await _callerResolver.ResolveAsync(cancellationToken);
        if (resolution.Denial is not null)
        {
            return StatusCode(
                resolution.Denial.StatusCode,
                new ApiErrorDto(resolution.Denial.Code, resolution.Denial.Message));
        }

        try
        {
            var result = await _sellerRequestService.ApproveAsync(
                id,
                resolution.Caller!.UserId,
                cancellationToken);
            return Ok(result);
        }
        catch (SellerRequestNotFoundException ex)
        {
            return NotFound(new ApiErrorDto(ex.Code, ex.Message));
        }
        catch (SellerRequestConflictException ex)
        {
            return Conflict(new ApiErrorDto(ex.Code, ex.Message));
        }
    }

    [HttpPost("{id:int}/reject")]
    [ProducesResponseType(typeof(SellerRequestDecisionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Reject(
        [FromRoute] int id,
        [FromBody] RejectSellerRequestDto? request,
        CancellationToken cancellationToken)
    {
        var resolution = await _callerResolver.ResolveAsync(cancellationToken);
        if (resolution.Denial is not null)
        {
            return StatusCode(
                resolution.Denial.StatusCode,
                new ApiErrorDto(resolution.Denial.Code, resolution.Denial.Message));
        }

        try
        {
            var result = await _sellerRequestService.RejectAsync(
                id,
                resolution.Caller!.UserId,
                request?.Reason,
                cancellationToken);
            return Ok(result);
        }
        catch (InvalidSellerRequestException ex)
        {
            return UnprocessableEntity(new ApiErrorDto(
                Code: ex.Code,
                Message: ex.Message,
                Details: ex.Details));
        }
        catch (SellerRequestNotFoundException ex)
        {
            return NotFound(new ApiErrorDto(ex.Code, ex.Message));
        }
        catch (SellerRequestConflictException ex)
        {
            return Conflict(new ApiErrorDto(ex.Code, ex.Message));
        }
    }
}

