using Microsoft.IdentityModel.Tokens;

namespace qatu_Backend.Api.Security;

public sealed class SupabaseJwksProvider
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(5) };
    private readonly string _uri;
    private readonly object _lock = new();
    private JsonWebKeySet _set = new();
    private DateTime _lastFetchUtc = DateTime.MinValue;

    public SupabaseJwksProvider(string uri) => _uri = uri;

    /*Get the public keys from supabase jwks endpoint and return the keys */
    public IEnumerable<SecurityKey> GetKeys(string? kid)
    {
        if (string.IsNullOrWhiteSpace(_uri))
        {
            return [];
        }

        // is simulate a cop of trafic light  with only one line
        lock (_lock)
        {
            var known = _set.Keys.Any(k => k.Kid == kid);
            if (!known && DateTime.UtcNow - _lastFetchUtc > TimeSpan.FromSeconds(30))
            {
                _lastFetchUtc = DateTime.UtcNow;
                try
                {
                    var json = Http.GetStringAsync(_uri).GetAwaiter().GetResult();
                    _set = new JsonWebKeySet(json);
                }
                catch
                {
                    // If fetching JWKS fails, token is rejected and retried after 30s.
                }
            }

            return _set.GetSigningKeys()
                .Concat(_set.Keys)
                .Where(k => string.IsNullOrEmpty(kid) || k.KeyId == kid)
                .ToList();
        }
    }
}

