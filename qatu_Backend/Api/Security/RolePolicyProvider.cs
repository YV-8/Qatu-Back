using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Api.Security;

public sealed class RolePolicyProvider : DefaultAuthorizationPolicyProvider
{
    public RolePolicyProvider(IOptions<AuthorizationOptions> options)
        : base(options)
    {
    }

    public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (policyName.StartsWith(AuthorizeRolesAttribute.PolicyPrefix, StringComparison.Ordinal))
        {
            var roles = policyName[AuthorizeRolesAttribute.PolicyPrefix.Length..]
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(Enum.Parse<AppRole>)
                .ToArray();

            return new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .AddRequirements(new RoleRequirement(roles))
                .Build();
        }

        return await base.GetPolicyAsync(policyName);
    }
}
