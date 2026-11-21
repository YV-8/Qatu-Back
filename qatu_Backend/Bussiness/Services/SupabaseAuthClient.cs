using System.Net.Http.Json;
using System.Text.Json;
using qatu_Backend.Bussiness.Interfaces;

namespace qatu_Backend.Bussiness.Services;

public sealed class SupabaseAuthClient(HttpClient httpClient) : ISupabaseAuthClient
{
    public async Task<SupabasePasswordGrant> RequestPasswordGrantAsync(
        string email,
        string password,
        CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PostAsJsonAsync(
            "token?grant_type=password",
            new { email, password },
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var code = response.StatusCode is System.Net.HttpStatusCode.BadRequest
                or System.Net.HttpStatusCode.Unauthorized
                or System.Net.HttpStatusCode.Forbidden
                ? "INVALID_CREDENTIALS"
                : "SUPABASE_AUTH_UNAVAILABLE";

            throw new SupabaseAuthException(
                code,
                code == "INVALID_CREDENTIALS"
                    ? "Email or password is incorrect."
                    : "The identity provider could not be reached.");
        }

        using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var json = await JsonDocument.ParseAsync(
            stream,
            cancellationToken: cancellationToken);

        var root = json.RootElement;
        var accessToken = root.TryGetProperty("access_token", out var tokenElement)
            ? tokenElement.GetString()
            : null;

        if (string.IsNullOrWhiteSpace(accessToken))
        {
            throw new SupabaseAuthException(
                "SUPABASE_AUTH_UNAVAILABLE",
                "The identity provider returned an unexpected response.");
        }

        var userElement = root.TryGetProperty("user", out var user)
            ? user
            : default;

        var userId = userElement.ValueKind == JsonValueKind.Object
            ? userElement.TryGetProperty("id", out var idElement)
                ? idElement.GetString()
                : null
            : null;

        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new SupabaseAuthException(
                "SUPABASE_AUTH_UNAVAILABLE",
                "The identity provider returned a token without a subject.");
        }

        string? userEmail = userElement.ValueKind == JsonValueKind.Object
            && userElement.TryGetProperty("email", out var emailElement)
            ? emailElement.GetString()
            : null;

        string? userName = null;
        if (userElement.ValueKind == JsonValueKind.Object
            && userElement.TryGetProperty("user_metadata", out var metadata)
            && metadata.ValueKind == JsonValueKind.Object
            && metadata.TryGetProperty("name", out var nameElement))
        {
            userName = nameElement.GetString();
        }

        return new SupabasePasswordGrant(
            accessToken,
            userId,
            userEmail,
            userName);
    }

    public async Task<SupabaseSignUpResult> SignUpAsync(
        string email,
        string password,
        string? name,
        CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PostAsJsonAsync(
            "signup",
            new
            {
                email,
                password,
                data = new { name }
            },
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            var alreadyExists =
                body.Contains("already", StringComparison.OrdinalIgnoreCase)
                || body.Contains("exists", StringComparison.OrdinalIgnoreCase)
                || body.Contains("registered", StringComparison.OrdinalIgnoreCase);

            var code = response.StatusCode is System.Net.HttpStatusCode.BadRequest
                or System.Net.HttpStatusCode.UnprocessableEntity
                ? alreadyExists ? "EMAIL_ALREADY_EXISTS" : "SIGNUP_REJECTED"
                : "SUPABASE_AUTH_UNAVAILABLE";

            throw new SupabaseAuthException(
                code,
                code == "EMAIL_ALREADY_EXISTS"
                    ? "An account with this email already exists."
                    : code == "SIGNUP_REJECTED"
                        ? "The identity provider rejected the registration."
                        : "The identity provider could not be reached.");
        }

        using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var json = await JsonDocument.ParseAsync(
            stream,
            cancellationToken: cancellationToken);

        var root = json.RootElement;
        var accessToken = root.TryGetProperty("access_token", out var tokenElement)
            ? tokenElement.GetString()
            : null;

        // Supabase wraps the user under "user" when a session is issued; without
        // email confirmation disabled it may return the user object at the root.
        var userElement = root.TryGetProperty("user", out var user) && user.ValueKind == JsonValueKind.Object
            ? user
            : root;

        var userId = userElement.TryGetProperty("id", out var idElement)
            ? idElement.GetString()
            : null;

        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new SupabaseAuthException(
                "SUPABASE_AUTH_UNAVAILABLE",
                "The identity provider returned an unexpected response.");
        }

        var userEmail = userElement.TryGetProperty("email", out var emailProperty)
            ? emailProperty.GetString()
            : null;

        string? userName = null;
        if (userElement.TryGetProperty("user_metadata", out var metadata)
            && metadata.ValueKind == JsonValueKind.Object
            && metadata.TryGetProperty("name", out var nameElement))
        {
            userName = nameElement.GetString();
        }

        return new SupabaseSignUpResult(
            accessToken,
            userId,
            userEmail,
            userName);
    }
}
