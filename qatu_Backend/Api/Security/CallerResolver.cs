using System.Security.Claims;
using qatu_Backend.Domain.Enums;
using qatu_Backend.Domain.Interfaces;

namespace qatu_Backend.Api.Security;

public interface ICallerResolver
{
    Task<CallerResolution> ResolveAsync(CancellationToken cancellationToken = default);
}

public sealed class CallerResolver : ICallerResolver
{
    public const string SubjectClaimType = "sub";

    public static readonly object HttpContextItemKey = new();

    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IUserRepository _users;

    public CallerResolver(
        IHttpContextAccessor httpContextAccessor,
        IUserRepository users)
    {
        _httpContextAccessor = httpContextAccessor;
        _users = users;
    }

    public async Task<CallerResolution> ResolveAsync(
        CancellationToken cancellationToken = default)
    {
        var httpContext = _httpContextAccessor.HttpContext
            ?? throw new InvalidOperationException(
                "Caller resolution requires an active HTTP request.");

        if (httpContext.Items.TryGetValue(HttpContextItemKey, out var cached)
            && cached is CallerResolution cachedResolution)
        {
            return cachedResolution;
        }

        var resolution = await ResolveFromDatabaseAsync(httpContext, cancellationToken);
        httpContext.Items[HttpContextItemKey] = resolution;
        return resolution;
    }

    private async Task<CallerResolution> ResolveFromDatabaseAsync(
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var externalIdentityId = httpContext.User.FindFirstValue(SubjectClaimType);

        if (string.IsNullOrWhiteSpace(externalIdentityId))
        {
            return Denied(
                StatusCodes.Status401Unauthorized,
                "AUTH_SUBJECT_MISSING",
                "The access token does not carry a subject claim.");
        }

        var user = await _users.GetByExternalIdentityIdAsync(
            externalIdentityId,
            cancellationToken);

        if (user is null)
        {
            return Denied(
                StatusCodes.Status403Forbidden,
                "FORBIDDEN_ROLE",
                "The authenticated account is not registered in Qatu.");
        }

        if (!user.IsActive)
        {
            return Denied(
                StatusCodes.Status403Forbidden,
                "ACCOUNT_SUSPENDED",
                "The account is suspended.");
        }

        if (user.SellerProfile is { Status: SellerStatus.Suspended })
        {
            return Denied(
                StatusCodes.Status403Forbidden,
                "ACCOUNT_SUSPENDED",
                "The seller account is suspended.");
        }

        var isApprovedSeller = user.SellerProfile is { Status: SellerStatus.Approved };
        var roles = new HashSet<AppRole> { AppRole.Buyer };

        if (isApprovedSeller)
        {
            roles.Add(AppRole.Seller);
        }

        if (user.Role == UserRole.Admin)
        {
            roles.Add(AppRole.Admin);
        }

        return new CallerResolution(
            new CallerContext(
                user.UserId,
                user.ExternalIdentityId,
                user.DisplayName,
                roles,
                isApprovedSeller ? user.SellerProfile!.SellerId : null,
                user.SellerProfile?.Status),
            Denial: null);
    }

    private static CallerResolution Denied(int statusCode, string code, string message) =>
        new(Caller: null, new CallerDenial(statusCode, code, message));
}
