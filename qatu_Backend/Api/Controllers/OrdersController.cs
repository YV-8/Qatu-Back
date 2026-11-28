using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using qatu_Backend.Api.Security;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.Bussiness.Services;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Api.Controllers;

[ApiController]
[Route("api/v1/orders")]
[AuthorizeRoles(AppRole.Buyer)]
public sealed class OrdersController : ControllerBase
{
    private readonly ICallerResolver _callerResolver;
    private readonly IOrderService _orderService;

    public OrdersController(ICallerResolver callerResolver, IOrderService orderService)
    {
        _callerResolver = callerResolver;
        _orderService = orderService;
    }

    [HttpPost]
    [EndpointSummary("Create an order and simulate payment")]
    [EndpointDescription("Creates an order for a list of products at their current USD prices and simulates payment without charging money. Returns paid and deducts stock when all items are available, or rejects insufficient stock with 409 and the available quantity without creating an order. Revalidates publication and prevents buying your own products. Requires an Idempotency-Key for safe retries.")]
    [ProducesResponseType(typeof(OrderResponseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(OrderErrorDto), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(
        [FromHeader(Name = "Idempotency-Key")] string idempotencyKey,
        [FromBody] CreateOrderRequestDto request,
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
            var order = await _orderService.CreateAndPayAsync(
                resolution.Caller!.UserId,
                idempotencyKey,
                request,
                cancellationToken);

            return CreatedAtAction(
                nameof(GetById),
                new { orderId = order.OrderId },
                order);
        }
        catch (OrderException exception)
        {
            return StatusCode(
                exception.StatusCode,
                new OrderErrorDto(exception.Code, exception.Message, exception.ProductId, exception.AvailableQuantity));
        }
    }

    [HttpGet]
    [EndpointSummary("Get my order history")]
    [EndpointDescription("Returns only the authenticated buyer's orders, newest first. Uses the product names and prices saved at purchase time. Page starts at 1; pageSize defaults to 10 and cannot exceed 100.")]
    [ProducesResponseType(typeof(BuyerOrderHistoryResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetHistory(
        CancellationToken cancellationToken,
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 10)
    {
        var resolution = await _callerResolver.ResolveAsync(cancellationToken);
        if (resolution.Denial is not null)
        {
            return StatusCode(
                resolution.Denial.StatusCode,
                new ApiErrorDto(resolution.Denial.Code, resolution.Denial.Message));
        }

        var history = await _orderService.GetHistoryAsync(
            resolution.Caller!.UserId, page, pageSize, cancellationToken);
        return Ok(history);
    }

    [HttpGet("{orderId:int}")]
    [EndpointSummary("Get an order")]
    [EndpointDescription("Returns an order only when it belongs to the authenticated buyer.")]
    [ProducesResponseType(typeof(OrderResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(
        int orderId,
        CancellationToken cancellationToken)
    {
        var resolution = await _callerResolver.ResolveAsync(cancellationToken);
        if (resolution.Denial is not null)
        {
            return StatusCode(
                resolution.Denial.StatusCode,
                new ApiErrorDto(resolution.Denial.Code, resolution.Denial.Message));
        }

        var order = await _orderService.GetByIdAsync(
            orderId,
            resolution.Caller!.UserId,
            cancellationToken);

        return order is null
            ? NotFound(new ApiErrorDto("ORDER_NOT_FOUND", "The order does not exist."))
            : Ok(order);
    }
}
