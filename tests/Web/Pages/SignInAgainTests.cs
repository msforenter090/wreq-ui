using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using NSubstitute;
using Wreq.Web.Api;
using Wreq.Web.Auth;
using Wreq.Web.Components.Layout;

namespace Wreq.Web.Tests.Pages;

// AC-65, seen from the box
public sealed class SignInAgainTests : PageTest
{
    private const string Renew = "wreq.renewSignIn";

    [Fact]
    public async Task The_box_asks_for_the_password_and_renews_the_cookie()
    {
        SignIns.SignInAsync("ana@example.org", "right", Arg.Any<CancellationToken>())
            .Returns(new SignedIn("new-token", new SignedInUser(Guid.NewGuid(), "Ana")));
        var box = Render<SignInAgain>();
        Assert.Empty(box.FindAll("dialog"));

        var answer = box.InvokeAsync(() => Session.SignInAgainAsync("old-token"));
        await box.WaitForElementAsync("dialog");
        Type(box, "Password", "right");
        await box.Find("form").SubmitAsync();

        Assert.True(await answer);
        Assert.Equal("new-token", (await Session.GetUserAsync()).Token);
        Assert.Empty(box.FindAll("dialog"));
        var call = Assert.Single(JSInterop.Invocations[Renew]);
        Assert.Equal(["/sign-in/renew", "Wreq-Ticket"], call.Arguments.Take(2));
        Assert.Equal(
            new RenewedSignIn("new-token", "Ana", "ana@example.org"),
            Services.GetRequiredService<SignInTickets>().Take((string)call.Arguments[2]!));
    }

    [Fact]
    public async Task A_wrong_password_is_asked_for_again()
    {
        SignIns.SignInAsync(default, default, default).ReturnsForAnyArgs(new ApiError(ApiErrorKind.NotSignedIn, "The password is not right."));
        var box = Render<SignInAgain>();
        _ = box.InvokeAsync(() => Session.SignInAgainAsync("old-token"));
        await box.WaitForElementAsync("dialog");
        Type(box, "Password", "wrong");
        await box.Find("form").SubmitAsync();

        Assert.Contains("The password is not right.", box.Find("[role=alert]").TextContent);
        Assert.Equal("", Field(box, "Password").GetAttribute("value"));
        Assert.True(Session.IsAsking);
        Assert.Empty(JSInterop.Invocations[Renew]);
    }

    [Fact]
    public async Task Not_now_closes_the_box_and_the_page_says_it()
    {
        var box = Render<SignInAgain>();
        var answer = box.InvokeAsync(() => Session.SignInAgainAsync("old-token"));
        await box.WaitForElementAsync("dialog");
        Click(box, "Not now");

        Assert.False(await answer);
        Assert.Empty(box.FindAll("dialog"));
        Assert.Contains("You are not signed in any more.", box.Find("[role=status]").TextContent);
        Click(box, "Sign in");
        await box.WaitForElementAsync("dialog");
    }

    // Then only the next page asks for the password.
    [Fact]
    public async Task The_page_goes_on_when_the_cookie_cannot_be_renewed()
    {
        SignIns.SignInAsync(default, default, default).ReturnsForAnyArgs(new SignedIn("new-token", new SignedInUser(Guid.NewGuid(), "Ana")));
        JSInterop.SetupVoid(Renew, _ => true).SetException(new JSException("Failed to fetch"));
        var box = Render<SignInAgain>();
        var answer = box.InvokeAsync(() => Session.SignInAgainAsync("old-token"));
        await box.WaitForElementAsync("dialog");
        await box.Find("form").SubmitAsync();

        Assert.True(await answer);
    }
}
