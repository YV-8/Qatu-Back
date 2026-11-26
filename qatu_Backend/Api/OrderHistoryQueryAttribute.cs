using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.OData.Extensions;
using Microsoft.AspNetCore.OData.Query;

namespace qatu_Backend.Api;

public sealed class OrderHistoryQueryAttribute : EnableQueryAttribute
{
    public override void OnActionExecuted(ActionExecutedContext context)
    {
        base.OnActionExecuted(context);

        if (context.Result is ObjectResult { StatusCode: null or StatusCodes.Status200OK } result
            && result.Value is not null)
        {
            var response = new Dictionary<string, object> { ["value"] = result.Value };
            if (context.HttpContext.Request.ODataFeature().TotalCount is long count)
                response["@odata.count"] = count;
            result.Value = response;
        }
    }
}
