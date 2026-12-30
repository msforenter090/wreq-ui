using System.Net;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Wreq.Web.Api;
using Wreq.Web.Components;
using Wreq.Web.Session;

namespace Wreq.Web.Tests.Components;

/// <summary>The page of the user's own account, and the box that asks for the password over any page.</summary>
public class AccountTests : BunitContext
{
    private static readonly DateTime Created = new(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc);

    private readonly IWreqApi _api = Substitute.For<IWreqApi>();
    private readonly AgentToken _laptop = new(Guid.NewGuid(), "Claude Code on my laptop", Created, Created.AddDays(3), Created.AddYears(50));
    private readonly AgentToken _old = new(Guid.NewGuid(), "An old one", Created.AddYears(-2), null, Created.AddYears(-1));

    public AccountTests()
    {
        this.AddSignedInUser();
        Services.AddSingleton(_api);
        _api.GetTokensAsync(Arg.Any<CancellationToken>()).Returns([_laptop, _old]);
    }

    [Fact]
    public void It_says_who_is_signed_in_and_which_tokens_there_are()
    {
        var page = Open();

        Assert.Equal(("Ana Author", "Ana Author", SignedIn.Email), (page.Find(".user").TextContent, page.Find("h1").TextContent, page.Find("h1 + p").TextContent));
        Assert.Equal(["last used on 2026-12-04, ends on 2076-12-01", "not used yet, ended on 2025-12-01"], page.FindAll(".token > span").Select(t => t.TextContent));
    }

    // AC-70
    [Fact]
    public async Task A_new_token_is_shown_once()
    {
        _api.CreateTokenAsync(Arg.Any<NewToken>(), Arg.Any<CancellationToken>()).Returns(new NewAgentToken("CI", "wreq_secret"));
        var page = Open();
        Button(page, "New token").Click();
        Assert.Equal("90", page.Find("#token-days").GetAttribute("value"));

        page.Find("#token-name").Input("CI");
        page.Find("#token-days").Input("7");
        page.Find("form[aria-label='New token']").Submit();

        await _api.Received(1).CreateTokenAsync(new NewToken("CI", 7), Arg.Any<CancellationToken>());
        await _api.Received(2).GetTokensAsync(Arg.Any<CancellationToken>());
        Assert.Equal("wreq_secret", page.Find("#new-token").GetAttribute("value"));

        Button(page, "Done").Click();
        Assert.DoesNotContain("wreq_secret", page.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void Refused_values_of_a_token_are_explained_at_their_field()
    {
        _api.CreateTokenAsync(Arg.Any<NewToken>(), Arg.Any<CancellationToken>()).ThrowsAsync(Refused("name", "Required."));
        var page = Open();
        Button(page, "New token").Click();

        page.Find("form[aria-label='New token']").Submit();

        Assert.Equal("Required.", page.Find("#token-name ~ .bad").TextContent);
    }

    // AC-71
    [Fact]
    public async Task A_token_is_withdrawn_after_one_more_question()
    {
        var page = Open();

        page.Find($"[aria-label='Withdraw {_laptop.Name}']").Click();
        Button(page, "Keep it").Click();
        page.Find($"[aria-label='Withdraw {_laptop.Name}']").Click();
        await _api.DidNotReceive().WithdrawTokenAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());

        _api.GetTokensAsync(Arg.Any<CancellationToken>()).Returns([_old]);
        Button(page, "Withdraw for good").Click();

        await _api.Received(1).WithdrawTokenAsync(_laptop.Id, Arg.Any<CancellationToken>());
        Assert.Equal(["An old one"], page.FindAll(".token strong").Select(t => t.TextContent));
    }

    // AC-69
    [Fact]
    public async Task After_a_new_password_the_page_goes_on_with_a_new_sign_in()
    {
        _api.SignInAsync(SignedIn.Email, "new password 1", Arg.Any<CancellationToken>()).Returns(new SignIn("new-token", SignedIn.Ana));
        var page = Open();

        ChangePassword(page, "old password 1", "new password 1", "new password 1");

        await _api.Received(1).ChangePasswordAsync(new PasswordChange("old password 1", "new password 1"), Arg.Any<CancellationToken>());
        Assert.Equal("new-token", await Services.GetRequiredService<ApiSession>().GetTokenAsync());
        Assert.Contains("Your password is changed.", page.Markup, StringComparison.Ordinal);
        Assert.All(page.FindAll("input[type=password]"), i => Assert.Equal("", i.GetAttribute("value")));
    }

    [Fact]
    public async Task A_mistyped_or_refused_password_is_explained_at_its_field()
    {
        _api.ChangePasswordAsync(Arg.Any<PasswordChange>(), Arg.Any<CancellationToken>()).ThrowsAsync(Refused("currentPassword", "This is not your password."));
        var page = Open();

        ChangePassword(page, "wrong", "new password 1", "new password 2");
        Assert.Equal("This is not the same as the new password.", page.Find("#repeated-password ~ .bad").TextContent);
        await _api.DidNotReceive().ChangePasswordAsync(Arg.Any<PasswordChange>(), Arg.Any<CancellationToken>());

        ChangePassword(page, "wrong", "new password 1", "new password 1");
        Assert.Equal("This is not your password.", page.Find("#current-password ~ .bad").TextContent);
        await _api.DidNotReceive().SignInAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    // AC-65
    [Fact]
    public void When_the_sign_in_ends_what_was_typed_stays_and_is_saved_after_signing_in_again()
    {
        const string Shop = """{"key":"SHOP","name":"Shop","workflow":{"name":"default","version":1},"createdAtUtc":"2026-12-30T10:00:00Z"}""";
        var ended = false;
        var api = new StubApi
        {
            Answer = (request, token) => request switch
            {
                "POST /sign-in" => (HttpStatusCode.OK, $$$"""{"token":"new-token","user":{"id":"{{{SignedIn.Ana.Id}}}","name":"Ana Author"}}"""),
                _ when ended && token != "new-token" => (HttpStatusCode.Unauthorized, ""),
                "GET /workflows" => (HttpStatusCode.OK, """[{"name":"default","version":1}]"""),
                "POST /projects" => (HttpStatusCode.Created, Shop),
                "GET /projects/SHOP/workflow" => (HttpStatusCode.OK, """{"name":"default","version":1,"definition":{"itemTypes":[],"linkTypes":[]}}"""),
                _ => (HttpStatusCode.OK, "[]"),
            },
        };
        Services.AddSingleton<IWreqApi>(services =>
            new WreqApi(new HttpClient(api) { BaseAddress = new Uri("http://api.test/") }, services.GetRequiredService<ApiSession>()));
        var page = Render<Routes>();
        page.WaitForElement(".top-line .primary").Click();
        page.WaitForElement("#project-name").Input("Shop");
        page.Find("#project-key").Input("SHOP");

        ended = true;
        page.Find("form[aria-label='New project']").Submit();

        page.WaitForElement("[role=dialog]");
        Assert.True(page.Find(".under").HasAttribute("inert"));
        Assert.Equal(SignedIn.Email, page.Find("#again-email").GetAttribute("value"));
        Assert.Equal("Shop", page.Find("#project-name").GetAttribute("value"));

        page.Find("#again-password").Input("a long password");
        page.Find("[role=dialog] form").Submit();

        page.WaitForAssertion(() => Assert.EndsWith("/projects/SHOP", Services.GetRequiredService<NavigationManager>().Uri, StringComparison.Ordinal));
        Assert.Empty(page.FindAll("[role=dialog]"));
        Assert.Equal(2, api.Sent.Count(s => s == """POST /projects {"key":"SHOP","name":"Shop","workflow":{"name":"default","version":1}}"""));
    }

    private IRenderedComponent<Routes> Open()
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo("/account");
        return Render<Routes>();
    }

    private static void ChangePassword(IRenderedComponent<Routes> page, string current, string password, string repeated)
    {
        page.Find("#current-password").Input(current);
        page.Find("#new-password").Input(password);
        page.Find("#repeated-password").Input(repeated);
        page.Find("section[aria-labelledby=password-title] form").Submit();
    }

    private static WreqApiException Refused(string place, string message) =>
        new("Not valid.", HttpStatusCode.BadRequest) { Errors = new Dictionary<string, string[]> { [place] = [message] } };

    private static IElement Button(IRenderedComponent<Routes> page, string text) => page.FindAll("button").Single(b => b.TextContent.Trim() == text);
}
