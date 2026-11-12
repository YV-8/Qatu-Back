using Microsoft.AspNetCore.Authorization;

namespace qatu_Backend.Api.Security;

public sealed class RoleAuthorizationHandler : AuthorizationHandler<RoleRequirement>
{
    public const string ForbiddenRoleCode = "FORBIDDEN_ROLE";

    private readonly ICallerResolver _callerResolver;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public RoleAuthorizationHandler(
        ICallerResolver callerResolver,
        IHttpContextAccessor httpContextAccessor)
    {
        _callerResolver = callerResolver;
        _httpContextAccessor = httpContextAccessor;
    }

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        RoleRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated != true)
        {
            return;
        }

        var cancellationToken =
            _httpContextAccessor.HttpContext?.RequestAborted ?? CancellationToken.None;

        var resolution = await _callerResolver.ResolveAsync(cancellationToken);

        if (resolution.Denial is not null)
        {
            context.Fail(new AuthorizationFailureReason(
                this,
                resolution.Denial.Code));
            return;
        }

        if (resolution.Caller is { } caller && requirement.Roles.Overlaps(caller.Roles))
        {
            context.Succeed(requirement);
            return;
        }

        context.Fail(new AuthorizationFailureReason(this, ForbiddenRoleCode));
    }
}
