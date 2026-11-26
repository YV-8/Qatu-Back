using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Query;
using qatu_Backend.Api.Security;
using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Api.Controllers;

[ApiController]
[Route("api/v1/admin/metrics/orders")]
[AuthorizeRoles(AppRole.Admin)]
public sealed class AdminOrderHistoryController(IAdminOrderHistoryService service) : ControllerBase
{
    [HttpGet]
    [EndpointSummary("Get the order history")]
    [EndpointDescription("Returns orders from all buyers and statuses. Supports $filter, $orderby, $select, $top, $skip and $count.")]
    [OrderHistoryQuery(
        MaxNodeCount = 20,
        MaxTop = 100,
        AllowedQueryOptions = AllowedQueryOptions.Filter | AllowedQueryOptions.OrderBy
            | AllowedQueryOptions.Select | AllowedQueryOptions.Top | AllowedQueryOptions.Skip
            | AllowedQueryOptions.Count)]
    [ProducesResponseType(typeof(OrderHistoryPageResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorDto), StatusCodes.Status403Forbidden)]
    public IQueryable<OrderHistoryResponse> Get() => service.GetHistory();
}
