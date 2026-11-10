using Microsoft.AspNetCore.Authorization;
using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Api.Security;

[AttributeUsage(
    AttributeTargets.Class | AttributeTargets.Method,
    AllowMultiple = false,
    Inherited = true)]
public sealed class AuthorizeRolesAttribute : AuthorizeAttribute
{
    public const string PolicyPrefix = "roles:";

    public AuthorizeRolesAttribute(params AppRole[] roles)
    {
        if (roles is null || roles.Length == 0)
        {
            throw new ArgumentException("At least one role is required.", nameof(roles));
        }

        RequiredRoles = roles.Distinct().Order().ToArray();
        Policy = BuildPolicy(RequiredRoles);
    }

    public IReadOnlyCollection<AppRole> RequiredRoles { get; }

    public static string BuildPolicy(IEnumerable<AppRole> roles) =>
        PolicyPrefix + string.Join(',', roles.Select(role => role.ToString()));
}
