using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using qatu_Backend.Bussiness.Dtos;

namespace qatu_Backend.Api.Security;

/// <summary>
/// Registers one fixed-window limiter per named policy and turns rejections
/// into the standard <c>429 {error:{code,message,requestId}}</c> envelope with a
/// <c>Retry-After</c> header.
/// </summary>
public static class RateLimitingSetup
{
    public const string RateLimitedCode = "RATE_LIMITED";
    public const string RateLimitedMessage = "Too many requests. Please try again later.";

    public static IServiceCollection AddQatuRateLimiting(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var options = configuration
            .GetSection("RateLimiting")
            .Get<RateLimitOptions>() ?? new RateLimitOptions();

        services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            AddPolicy(limiter, RateLimitPolicyNames.Comments, options.Comments);
            AddPolicy(limiter, RateLimitPolicyNames.Orders, options.Orders);
            AddPolicy(limiter, RateLimitPolicyNames.Support, options.Support);
            AddPolicy(limiter, RateLimitPolicyNames.SellerRequests, options.SellerRequests);
            AddPolicy(limiter, RateLimitPolicyNames.AuthLogin, options.AuthLogin);
            AddPolicy(limiter, RateLimitPolicyNames.AuthRegister, options.AuthRegister);

            limiter.OnRejected = WriteRateLimitedResponseAsync;
        });

        return services;
    }

    /// <summary>
    /// Partition per authenticated user, falling back to the caller IP for
    /// anonymous traffic. The rate limiter must run after authentication so the
    /// user identity is available.
    /// </summary>
    public static string ResolvePartitionKey(HttpContext context) =>
        context.User.FindFirstValue("sub")
        ?? context.User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? context.Connection.RemoteIpAddress?.ToString()
        ?? "anonymous";

    private static void AddPolicy(
        RateLimiterOptions limiter,
        string name,
        RateLimitPolicyOptions policy) =>
        limiter.AddPolicy(name, context => RateLimitPartition.GetFixedWindowLimiter(
            $"{name}:{ResolvePartitionKey(context)}",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = Math.Max(1, policy.PermitLimit),
                Window = TimeSpan.FromSeconds(
                    policy.WindowSeconds > 0 ? policy.WindowSeconds : 60),
                QueueLimit = 0,
                AutoReplenishment = true
            }));

    private static async ValueTask WriteRateLimitedResponseAsync(
        OnRejectedContext context,
        CancellationToken cancellationToken)
    {
        var httpContext = context.HttpContext;
        var response = httpContext.Response;
        var retryAfterSeconds = 60;

        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
            && retryAfter > TimeSpan.Zero)
        {
            retryAfterSeconds = (int)Math.Ceiling(retryAfter.TotalSeconds);
        }

        var requestId = httpContext.TraceIdentifier;

        response.StatusCode = StatusCodes.Status429TooManyRequests;
        response.Headers["Retry-After"] =
            retryAfterSeconds.ToString(CultureInfo.InvariantCulture);
        response.Headers["X-Request-Id"] = requestId;

        await response.WriteAsJsonAsync(
            new AuthErrorEnvelope(new AuthErrorBody(
                RateLimitedCode,
                RateLimitedMessage,
                requestId)),
            cancellationToken);
    }
}
