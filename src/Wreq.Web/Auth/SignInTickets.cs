using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace Wreq.Web.Auth;

/// <summary>A sign-in that happened on an open page and has to get into the cookie.</summary>
public sealed record RenewedSignIn(string Token, string Name, string Email);

/// <summary>
/// An open page cannot change the cookie, only a request of the browser can. The browser must not see the token. So it gets
/// a ticket, and sends that. A ticket works once, and only for a minute.
/// </summary>
public sealed class SignInTickets(TimeProvider time)
{
    private static readonly TimeSpan _lifetime = TimeSpan.FromMinutes(1);

    private readonly ConcurrentDictionary<string, (RenewedSignIn SignIn, DateTimeOffset EndsAt)> _tickets = new();

    public string Add(RenewedSignIn signIn)
    {
        var now = time.GetUtcNow();
        foreach (var (old, (_, endsAt)) in _tickets)
        {
            if (endsAt <= now)
            {
                _tickets.TryRemove(old, out _);
            }
        }

        var ticket = RandomNumberGenerator.GetHexString(64);
        _tickets[ticket] = (signIn, now + _lifetime);
        return ticket;
    }

    public RenewedSignIn? Take(string ticket) =>
        _tickets.TryRemove(ticket, out var found) && found.EndsAt > time.GetUtcNow() ? found.SignIn : null;
}
