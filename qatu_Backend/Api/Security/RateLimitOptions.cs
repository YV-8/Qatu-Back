namespace qatu_Backend.Api.Security;

/// <summary>
/// Names of the rate limiting policies registered by the API. Sensitive
/// endpoints opt in with <c>[EnableRateLimiting(RateLimitPolicyNames.X)]</c>.
/// </summary>
public static class RateLimitPolicyNames
{
    public const string Comments = "comments";
    public const string Orders = "orders";
    public const string Support = "support";
    public const string SellerRequests = "seller-requests";
    public const string AuthLogin = "auth-login";
    public const string AuthRegister = "auth-register";
}

/// <summary>
/// Rate limiting configuration, bound from <c>RateLimiting</c>. Defaults follow
/// the ticket figures (comments 5/min, orders 10/min) and are overridable per
/// environment.
/// </summary>
public sealed class RateLimitOptions
{
    public RateLimitPolicyOptions Comments { get; init; } = new() { PermitLimit = 5 };

    public RateLimitPolicyOptions Orders { get; init; } = new() { PermitLimit = 10 };

    public RateLimitPolicyOptions Support { get; init; } = new() { PermitLimit = 5 };

    public RateLimitPolicyOptions SellerRequests { get; init; } = new() { PermitLimit = 10 };

    public RateLimitPolicyOptions AuthLogin { get; init; } = new() { PermitLimit = 10 };

    public RateLimitPolicyOptions AuthRegister { get; init; } = new() { PermitLimit = 5 };
}

public sealed class RateLimitPolicyOptions
{
    public int PermitLimit { get; init; }

    public int WindowSeconds { get; init; } = 60;
}
