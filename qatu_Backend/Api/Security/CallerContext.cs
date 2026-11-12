using qatu_Backend.Domain.Enums;

namespace qatu_Backend.Api.Security;

public sealed record CallerContext(
    Guid UserId,
    string ExternalIdentityId,
    string DisplayName,
    IReadOnlySet<AppRole> Roles,
    Guid? SellerId,
    SellerStatus? SellerStatus);

public sealed record CallerDenial(int StatusCode, string Code, string Message);

public sealed record CallerResolution(CallerContext? Caller, CallerDenial? Denial);
