using System.Buffers.Text;
using System.Security.Claims;
using System.Security.Cryptography;

namespace Wreq.Web.Session;

/// <summary>
/// An open page is only a connection, and cannot give the browser a cookie. After signing in again it leaves the new sign-in
/// here, and the browser fetches it with a code that works once and for a minute.
/// </summary>
public sealed class SignInHandover(TimeProvider clock)
{
    private static readonly TimeSpan Lasts = TimeSpan.FromMinutes(1);

    private readonly Dictionary<string, (ClaimsPrincipal User, DateTimeOffset Added)> _waiting = new(StringComparer.Ordinal);
    private readonly Lock _lock = new();

    public string Add(ClaimsPrincipal user)
    {
        var code = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        lock (_lock)
        {
            foreach (var old in _waiting.Where(w => IsOld(w.Value.Added)).Select(w => w.Key).ToList())
            {
                _waiting.Remove(old);
            }

            _waiting[code] = (user, clock.GetUtcNow());
        }

        return code;
    }

    public ClaimsPrincipal? Take(string code)
    {
        lock (_lock)
        {
            return _waiting.Remove(code, out var waiting) && !IsOld(waiting.Added) ? waiting.User : null;
        }
    }

    private bool IsOld(DateTimeOffset added) => clock.GetUtcNow() - added >= Lasts;
}
