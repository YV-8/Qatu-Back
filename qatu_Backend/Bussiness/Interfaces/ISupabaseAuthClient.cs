namespace qatu_Backend.Bussiness.Interfaces;

public interface ISupabaseAuthClient
{
    Task<SupabasePasswordGrant> RequestPasswordGrantAsync(
        string email,
        string password,
        CancellationToken cancellationToken = default);

    Task<SupabaseSignUpResult> SignUpAsync(
        string email,
        string password,
        string? name,
        CancellationToken cancellationToken = default);
}

public sealed record SupabasePasswordGrant(
    string AccessToken,
    string UserId,
    string? Email,
    string? Name);

public sealed record SupabaseSignUpResult(
    string? AccessToken,
    string UserId,
    string? Email,
    string? Name);

public sealed class SupabaseAuthException : Exception
{
    public SupabaseAuthException(string code, string message)
        : base(message) =>
        Code = code;

    public string Code { get; }
}
