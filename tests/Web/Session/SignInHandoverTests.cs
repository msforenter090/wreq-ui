using System.Security.Claims;
using NSubstitute;
using Wreq.Web.Session;

namespace Wreq.Web.Tests.Session;

public class SignInHandoverTests
{
    private readonly TimeProvider _clock = Substitute.For<TimeProvider>();
    private readonly ClaimsPrincipal _ana = new();
    private readonly ClaimsPrincipal _bo = new();

    public SignInHandoverTests() => At(0);

    [Fact]
    public void A_code_works_once_and_only_for_its_own_sign_in()
    {
        var handover = new SignInHandover(_clock);
        var (ana, bo) = (handover.Add(_ana), handover.Add(_bo));

        Assert.NotEqual(ana, bo);
        Assert.Same(_bo, handover.Take(bo));
        Assert.Null(handover.Take(bo));
        Assert.Null(handover.Take("something else"));
        Assert.Same(_ana, handover.Take(ana));
    }

    [Theory]
    [InlineData(59, true)]
    [InlineData(60, false)]
    public void A_code_works_for_a_minute(int seconds, bool works)
    {
        var handover = new SignInHandover(_clock);
        var code = handover.Add(_ana);

        At(seconds);

        Assert.Equal(works, handover.Take(code) is not null);
    }

    private void At(int seconds) => _clock.GetUtcNow().Returns(DateTimeOffset.UnixEpoch.AddSeconds(seconds));
}
