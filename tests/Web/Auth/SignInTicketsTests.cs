using Microsoft.Extensions.Time.Testing;
using Wreq.Web.Auth;

namespace Wreq.Web.Tests.Auth;

public sealed class SignInTicketsTests
{
    private static readonly RenewedSignIn _signIn = new("token", "Ana", "ana@example.org");

    private readonly FakeTimeProvider _time = new();
    private readonly SignInTickets _tickets;

    public SignInTicketsTests() => _tickets = new SignInTickets(_time);

    [Fact]
    public void A_ticket_works_once()
    {
        var ticket = _tickets.Add(_signIn);

        Assert.Equal(_signIn, _tickets.Take(ticket));
        Assert.Null(_tickets.Take(ticket));
        Assert.Null(_tickets.Take(""));
        Assert.Equal(64, ticket.Length);
        Assert.NotEqual(ticket, _tickets.Add(_signIn));
    }

    [Fact]
    public void A_ticket_works_for_a_minute()
    {
        var (first, second) = (_tickets.Add(_signIn), _tickets.Add(_signIn));
        _time.Advance(TimeSpan.FromSeconds(59));
        Assert.NotNull(_tickets.Take(first));
        _time.Advance(TimeSpan.FromSeconds(1));
        Assert.Null(_tickets.Take(second));
    }
}
