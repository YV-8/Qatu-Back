using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Http;
using qatu_Backend.Api.Security;

namespace qatu_Backend.UnitTests.Security;

public sealed class WebApiAuthorizationResultHandlerTests
{
    [Fact]
    public async Task HandleAsync_WhenAccountIsSuspended_Writes403EnvelopeWithRequestId()
    {
        var context = CreateContext(
            new CallerResolution(
                Caller: null,
                new CallerDenial(403, "ACCOUNT_SUSPENDED", "The account is suspended.")));

        var nextCalled = false;
        await CreateHandler().HandleAsync(
            _ =>
            {
                nextCalled = true;
                return Task.CompletedTask;
            },
            context,
            Policy(),
            PolicyAuthorizationResult.Forbid());

        Assert.False(nextCalled);
        Assert.Equal(StatusCodes.Status403Forbidden, context.Response.StatusCode);
        Assert.Equal("req-123", context.Response.Headers["X-Request-Id"]);

        var error = await ReadErrorAsync(context);
        Assert.Equal("ACCOUNT_SUSPENDED", error.GetProperty("code").GetString());
        Assert.Equal("The account is suspended.", error.GetProperty("message").GetString());
        Assert.Equal("req-123", error.GetProperty("requestId").GetString());
    }

    [Fact]
    public async Task HandleAsync_WhenNoDenialIsRecorded_DefaultsToForbiddenRole()
    {
        var context = CreateContext(resolution: null);

        await CreateHandler().HandleAsync(
            _ => Task.CompletedTask,
            context,
            Policy(),
            PolicyAuthorizationResult.Forbid());

        Assert.Equal(StatusCodes.Status403Forbidden, context.Response.StatusCode);

        var error = await ReadErrorAsync(context);
        Assert.Equal("FORBIDDEN_ROLE", error.GetProperty("code").GetString());
    }

    [Fact]
    public async Task HandleAsync_WhenSubjectIsMissing_Writes401Envelope()
    {
        var context = CreateContext(
            new CallerResolution(
                Caller: null,
                new CallerDenial(401, "AUTH_SUBJECT_MISSING", "Missing subject.")));

        await CreateHandler().HandleAsync(
            _ => Task.CompletedTask,
            context,
            Policy(),
            PolicyAuthorizationResult.Forbid());

        Assert.Equal(StatusCodes.Status401Unauthorized, context.Response.StatusCode);
        Assert.Equal("Bearer", context.Response.Headers.WWWAuthenticate.ToString());

        var error = await ReadErrorAsync(context);
        Assert.Equal("AUTH_SUBJECT_MISSING", error.GetProperty("code").GetString());
    }

    [Fact]
    public async Task HandleAsync_WhenAuthorized_InvokesNext()
    {
        var context = CreateContext(resolution: null);
        var nextCalled = false;

        await CreateHandler().HandleAsync(
            _ =>
            {
                nextCalled = true;
                return Task.CompletedTask;
            },
            context,
            Policy(),
            PolicyAuthorizationResult.Success());

        Assert.True(nextCalled);
    }

    private static WebApiAuthorizationResultHandler CreateHandler() => new();

    private static AuthorizationPolicy Policy() =>
        new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();

    private static DefaultHttpContext CreateContext(CallerResolution? resolution)
    {
        var context = new DefaultHttpContext
        {
            TraceIdentifier = "req-123"
        };
        context.Response.Body = new MemoryStream();

        if (resolution is not null)
        {
            context.Items[CallerResolver.HttpContextItemKey] = resolution;
        }

        return context;
    }

    private static async Task<JsonElement> ReadErrorAsync(HttpContext context)
    {
        context.Response.Body.Position = 0;
        using var document = await JsonDocument.ParseAsync(context.Response.Body);
        return document.RootElement.GetProperty("error").Clone();
    }
}
