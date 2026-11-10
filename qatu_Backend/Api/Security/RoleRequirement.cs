using Microsoft.AspNetCore.Authorization;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Api.Security;

public sealed class RoleRequirement : IAuthorizationRequirement
{
    public RoleRequirement(IEnumerable<AppRole> roles)
    {
        Roles = roles.ToHashSet();
    }

    public IReadOnlySet<AppRole> Roles { get; }
}
