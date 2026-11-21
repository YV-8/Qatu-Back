using System.Net;
using System.Text;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.Bussiness.Services;

namespace qatu_Backend.UnitTests.Bussiness;

public sealed class SupabaseAuthClientTests
{
    [Fact]
    public async Task RequestPasswordGrant_PostsToTokenEndpointWithApiKeyAndParsesResponse()
    {
        var handler = new StubHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """
                    {
                      "access_token": "sb-access-token",
                      "token_type": "bearer",
                      "user": {
                        "id": "8e5f1c9a-0000-4000-8000-000000000001",
                        "email": "ana@qatu.example.com",
                        "user_metadata": { "name": "Ana Torres" }
                      }
                    }
                    """,
                    Encoding.UTF8,
                    "application/json")
            });
        var client = CreateClient(handler);

        var grant = await client.RequestPasswordGrantAsync(
            "ana@qatu.example.com",
            "secreto123");

        Assert.Equal("sb-access-token", grant.AccessToken);
        Assert.Equal("8e5f1c9a-0000-4000-8000-000000000001", grant.UserId);
        Assert.Equal("ana@qatu.example.com", grant.Email);
        Assert.Equal("Ana Torres", grant.Name);

        Assert.NotNull(handler.LastRequest);
        Assert.Equal(
            "https://test-project.supabase.co/auth/v1/token?grant_type=password",
            handler.LastRequest.RequestUri!.ToString());
        Assert.Equal(
            "sb_publishable_test-key",
            handler.LastRequest.Headers.GetValues("apikey").Single());
        Assert.Equal(HttpMethod.Post, handler.LastRequest.Method);
    }

    [Fact]
    public async Task RequestPasswordGrant_WhenSupabaseRejectsCredentials_ThrowsInvalidCredentials()
    {
        var handler = new StubHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.BadRequest)
            {
                Content = new StringContent(
                    """{"error":"invalid_grant","error_description":"Invalid login credentials"}""",
                    Encoding.UTF8,
                    "application/json")
            });
        var client = CreateClient(handler);

        var exception = await Assert.ThrowsAsync<SupabaseAuthException>(
            () => client.RequestPasswordGrantAsync(
                "ana@qatu.example.com",
                "wrong"));

        Assert.Equal("INVALID_CREDENTIALS", exception.Code);
    }

    [Fact]
    public async Task SignUp_PostsToSignupEndpointAndParsesUserWithoutToken()
    {
        var handler = new StubHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """
                    {
                      "user": {
                        "id": "8e5f1c9a-0000-4000-8000-0000000000aa",
                        "email": "nuevo@qatu.example.com",
                        "email_confirmed_at": null,
                        "user_metadata": { "name": "Nuevo Usuario" }
                      }
                    }
                    """,
                    Encoding.UTF8,
                    "application/json")
            });
        var client = CreateClient(handler);

        var result = await client.SignUpAsync(
            "nuevo@qatu.example.com",
            "secreto123",
            "Nuevo Usuario");

        Assert.Null(result.AccessToken);
        Assert.Equal("8e5f1c9a-0000-4000-8000-0000000000aa", result.UserId);
        Assert.Equal("nuevo@qatu.example.com", result.Email);
        Assert.Equal("Nuevo Usuario", result.Name);

        Assert.NotNull(handler.LastRequest);
        Assert.Equal(
            "https://test-project.supabase.co/auth/v1/signup",
            handler.LastRequest.RequestUri!.ToString());
        Assert.Equal(
            "sb_publishable_test-key",
            handler.LastRequest.Headers.GetValues("apikey").Single());
    }

    [Fact]
    public async Task SignUp_WhenSupabaseReturnsAccessToken_ParsesIt()
    {
        var handler = new StubHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """
                    {
                      "access_token": "sb-signup-token",
                      "token_type": "bearer",
                      "user": {
                        "id": "8e5f1c9a-0000-4000-8000-0000000000bb",
                        "email": "auto@qatu.example.com",
                        "user_metadata": { "name": "Auto Confirm" }
                      }
                    }
                    """,
                    Encoding.UTF8,
                    "application/json")
            });
        var client = CreateClient(handler);

        var result = await client.SignUpAsync("auto@qatu.example.com", "secreto123", null);

        Assert.Equal("sb-signup-token", result.AccessToken);
        Assert.Equal("8e5f1c9a-0000-4000-8000-0000000000bb", result.UserId);
    }

    [Fact]
    public async Task SignUp_WhenEmailExists_ThrowsEmailAlreadyExists()
    {
        var handler = new StubHttpMessageHandler(_ =>
            new HttpResponseMessage((HttpStatusCode)422)
            {
                Content = new StringContent(
                    """{"code":422,"error_code":"user_already_exists","msg":"User already registered"}""",
                    Encoding.UTF8,
                    "application/json")
            });
        var client = CreateClient(handler);

        var exception = await Assert.ThrowsAsync<SupabaseAuthException>(
            () => client.SignUpAsync("dup@qatu.example.com", "secreto123", null));

        Assert.Equal("EMAIL_ALREADY_EXISTS", exception.Code);
    }

    private static SupabaseAuthClient CreateClient(StubHttpMessageHandler handler)
    {
        var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://test-project.supabase.co/auth/v1/")
        };
        httpClient.DefaultRequestHeaders.Add("apikey", "sb_publishable_test-key");
        return new SupabaseAuthClient(httpClient);
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;

        public StubHttpMessageHandler(
            Func<HttpRequestMessage, HttpResponseMessage> responder) =>
            _responder = responder;

        public HttpRequestMessage? LastRequest { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            LastRequest = request;
            return Task.FromResult(_responder(request));
        }
    }
}
