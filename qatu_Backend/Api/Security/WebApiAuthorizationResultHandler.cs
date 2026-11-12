using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using qatu_Backend.Bussiness.Dtos;

namespace qatu_Backend.Api.Security;

public sealed class WebApiAuthorizationResultHandler : IAuthorizationMiddlewareResultHandler
{
    private static readonly AuthorizationMiddlewareResultHandler DefaultHandler = new();

    public async Task HandleAsync(
        RequestDelegate next,
        HttpContext context,
        AuthorizationPolicy policy,
        PolicyAuthorizationResult authorizeResult)
    {
        if (authorizeResult.Succeeded)
        {
            await next(context);
            return;
        }

        if (!authorizeResult.Forbidden)
        {
            await DefaultHandler.HandleAsync(next, context, policy, authorizeResult);
            return;
        }

        var denial = GetDenial(context);
        var statusCode = denial?.StatusCode ?? StatusCodes.Status403Forbidden;
        var requestId = context.TraceIdentifier;

        context.Response.StatusCode = statusCode;
        context.Response.Headers["X-Request-Id"] = requestId;

        if (statusCode == StatusCodes.Status401Unauthorized)
        {
            context.Response.Headers.WWWAuthenticate = "Bearer";
        }

        await context.Response.WriteAsJsonAsync(
            new AuthErrorEnvelope(new AuthErrorBody(
                denial?.Code ?? RoleAuthorizationHandler.ForbiddenRoleCode,
                denial?.Message
                    ?? "The authenticated account is not allowed to perform this operation.",
                requestId)),
            cancellationToken: context.RequestAborted);
    }

    private static CallerDenial? GetDenial(HttpContext context) =>
        context.Items.TryGetValue(CallerResolver.HttpContextItemKey, out var value)
            && value is CallerResolution resolution
                ? resolution.Denial
                : null;
}
