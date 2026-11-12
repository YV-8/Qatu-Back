using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using qatu_Backend.DataAccess.Repositories;

namespace qatu_Backend.Api.Security;

public sealed class DbRoleClaimsTransformation(ApplicationDbContext db) : IClaimsTransformation
{
    public async Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        var sub = principal.FindFirst("sub")?.Value;
        if (sub is null || principal.HasClaim(c => c.Type == "qatu_uid"))
        {
            return principal;
        }

        var user = await db.Users.AsNoTracking()
            .FirstOrDefaultAsync(u => u.ExternalIdentityId == sub);
        if (user is null || !user.IsActive)
        {
            return principal;
        }

        var identity = new ClaimsIdentity();
        identity.AddClaim(new Claim("qatu_uid", user.UserId.ToString()));
        identity.AddClaim(new Claim(ClaimTypes.Role, user.Role.ToString()));
        principal.AddIdentity(identity);
        return principal;
    }
}

