using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Server;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NSubstitute;
using Wreq.Web.Api;
using Wreq.Web.Auth;

namespace Wreq.Web.Tests.Auth;

/// <summary>What the browser gets, and what it can ask for.</summary>
public sealed class SiteTests : IDisposable
{
    private readonly Site _site = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // AC-63
    [Fact]
    public async Task The_page_that_was_asked_for_opens_after_signing_in()
    {
        using var browser = _site.Browser();

        var asked = await browser.GetAsync("/projects/WREQ?item=1&q=a%20b", Ct);
        Assert.Equal(HttpStatusCode.Redirect, asked.StatusCode);
        Assert.Equal("http://localhost/sign-in?next=%2Fprojects%2FWREQ%3Fitem%3D1%26q%3Da%2520b", asked.Headers.Location!.ToString());

        var signedIn = await Site.SendSignInAsync(browser, asked.Headers.Location.PathAndQuery);
        Assert.Equal(HttpStatusCode.Redirect, signedIn.StatusCode);
        Assert.Equal("/projects/WREQ?item=1&q=a%20b", TargetOf(signedIn));
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync(signedIn.Headers.Location, Ct)).StatusCode);
    }

    // AC-37
    [Fact]
    public void A_text_of_900_KB_fits_into_one_message_of_the_browser()
    {
        // The name of the hub is no public class of ASP.NET.
        var hub = typeof(CircuitOptions).Assembly.GetType("Microsoft.AspNetCore.Components.Server.ComponentHub", throwOnError: true)!;
        var options = (IOptions<HubOptions>)_site.Services.GetRequiredService(typeof(IOptions<>).MakeGenericType(typeof(HubOptions<>).MakeGenericType(hub)));

        // In the message, a line end or a quotation mark takes two characters.
        Assert.InRange(options.Value.MaximumReceiveMessageSize ?? long.MaxValue, 2 * 900_000, long.MaxValue);
    }

    // AC-64
    [Fact]
    public async Task A_refused_sign_in_keeps_the_address_and_forgets_the_password()
    {
        _site.Api.SignInAsync("ana@example.org", "wrong-one", Arg.Any<CancellationToken>())
            .Returns(new ApiError(ApiErrorKind.NotSignedIn, "The email address or the password is not right.", "signIn.failed"));
        using var browser = _site.Browser();

        var answer = await Site.SendSignInAsync(browser, "/sign-in", "wrong-one");

        var page = await answer.Content.ReadAsStringAsync(Ct);
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        Assert.Contains("The email address or the password is not right.", page);
        Assert.Contains("value=\"ana@example.org\"", page);
        Assert.DoesNotContain("wrong-one", page);
        Assert.False(answer.Headers.Contains("Set-Cookie"));
    }

    // AC-68
    [Theory]
    [InlineData("https://example.org/")]
    [InlineData("//example.org")]
    [InlineData("/\\example.org")]
    [InlineData("\\\\example.org")]
    [InlineData("/\t/example.org")]
    [InlineData("javascript:alert(1)")]
    [InlineData("~/account")]
    [InlineData("account")]
    [InlineData("")]
    public async Task Signing_in_does_not_lead_to_another_site(string next)
    {
        using var browser = _site.Browser();

        Assert.Equal("/", TargetOf(await Site.SendSignInAsync(browser, $"/sign-in?next={Uri.EscapeDataString(next)}")));
    }

    // AC-67
    [Fact]
    public async Task The_token_is_only_in_a_cookie_that_no_script_can_read()
    {
        using var browser = _site.Browser();

        var signedIn = await Site.SendSignInAsync(browser, "/sign-in");
        var page = await browser.GetAsync("/", Ct);

        var cookie = Assert.Single(signedIn.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith("wreq-web-sign-in=", cookie);
        Assert.Contains("httponly", cookie);
        Assert.Contains("samesite=lax", cookie);
        Assert.Contains("max-age", cookie.Replace("expires=", "max-age="));
        Assert.DoesNotContain(Site.Token, cookie);
        Assert.DoesNotContain(Site.Token, await page.Content.ReadAsStringAsync(Ct));
    }

    // AC-66
    [Fact]
    public async Task Signing_out_ends_the_sign_in_in_the_API_too()
    {
        using var browser = await _site.SignedInAsync();

        var signedOut = await browser.PostAsync("/sign-out", null, Ct);

        Assert.Equal("/sign-in", TargetOf(signedOut));
        await _site.Api.Received(1).SignOutAsync(Site.Token, Arg.Any<CancellationToken>());
        Assert.StartsWith("/sign-in?next=", TargetOf(await browser.GetAsync("/", Ct)));
    }

    [Fact]
    public async Task Signing_out_says_when_the_API_was_not_reached()
    {
        _site.Api.SignOutAsync(Site.Token, Arg.Any<CancellationToken>()).Returns(new ApiError(ApiErrorKind.NoAnswer, "No."));
        using var browser = await _site.SignedInAsync();

        var signedOut = await browser.PostAsync("/sign-out", null, Ct);

        Assert.Contains("wreq could not be reached", await browser.GetStringAsync(signedOut.Headers.Location, Ct));
        Assert.StartsWith("/sign-in?next=", TargetOf(await browser.GetAsync("/", Ct)));
    }

    // The 14 days are a rule of the API, so each page that is loaded asks. The files of a page do not.
    [Fact]
    public async Task A_sign_in_that_has_ended_leads_to_the_sign_in_page()
    {
        using var browser = await _site.SignedInAsync();
        await browser.GetAsync("/", Ct);
        await browser.GetAsync("/theme.js", Ct);
        await _site.Api.Received(1).GetAccountAsync(Site.Token, Arg.Any<CancellationToken>());

        _site.Api.GetAccountAsync(Site.Token, Arg.Any<CancellationToken>()).Returns(new ApiError(ApiErrorKind.NotSignedIn, "No."));
        var ended = await browser.GetAsync("/account", Ct);

        Assert.Equal("/sign-in?next=%2Faccount", TargetOf(ended));
        Assert.Contains("wreq-web-sign-in=;", Assert.Single(ended.Headers.GetValues("Set-Cookie")));
    }

    // AC-42: the page itself says that the API cannot be reached.
    [Fact]
    public async Task Without_the_API_a_page_still_opens()
    {
        using var browser = await _site.SignedInAsync();
        _site.Api.GetAccountAsync(Site.Token, Arg.Any<CancellationToken>()).Returns(new ApiError(ApiErrorKind.NoAnswer, "No."));

        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/", Ct)).StatusCode);
    }

    // AC-65: the cookie gets the new token, and the browser never sees it.
    [Fact]
    public async Task A_ticket_renews_the_cookie()
    {
        const string NewToken = "wreq_the-new-token";
        _site.Api.GetAccountAsync(NewToken, Arg.Any<CancellationToken>()).Returns(new Account(Guid.NewGuid(), "Ana", "ana@example.org"));
        using var browser = await _site.SignedInAsync();
        var ticket = _site.Services.GetRequiredService<SignInTickets>().Add(new RenewedSignIn(NewToken, "Ana", "ana@example.org"));

        Assert.Equal(HttpStatusCode.BadRequest, (await RenewAsync("wrong")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await RenewAsync(ticket)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await RenewAsync(ticket)).StatusCode);

        await browser.GetAsync("/", Ct);
        await _site.Api.Received(1).GetAccountAsync(NewToken, Arg.Any<CancellationToken>());
        await _site.Api.DidNotReceive().GetAccountAsync(Site.Token, Arg.Any<CancellationToken>());

        Task<HttpResponseMessage> RenewAsync(string value)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, "/sign-in/renew") { Headers = { { "Wreq-Ticket", value } } };
            return browser.SendAsync(request, Ct);
        }
    }

    [Theory]
    [InlineData("/sign-out")]
    [InlineData("/sign-in/renew")]
    [InlineData("/sign-in")]
    public async Task Another_site_cannot_send_anything(string path)
    {
        using var browser = await _site.SignedInAsync();
        _site.Api.ClearReceivedCalls();
        var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Headers = { { "Sec-Fetch-Site", "cross-site" }, { "Origin", "https://example.org" } },
            Content = new FormUrlEncodedContent([new("_handler", "sign-in"), new("Email", "ana@example.org"), new("Password", "right")]),
        };

        Assert.Equal(HttpStatusCode.BadRequest, (await browser.SendAsync(request, Ct)).StatusCode);
        Assert.DoesNotContain(_site.Api.ReceivedCalls(), call => call.GetMethodInfo().Name != nameof(ISignInApi.GetAccountAsync));
    }

    // AC-45
    [Theory]
    [InlineData("example.org", 400)]
    [InlineData("example.org:5090", 400)]
    [InlineData("localhost.example.org", 400)]
    [InlineData("localhost:5090", 200)]
    [InlineData("127.0.0.1", 200)]
    public async Task Another_host_name_is_refused(string host, int expected)
    {
        using var browser = _site.Browser();
        var request = new HttpRequestMessage(HttpMethod.Get, "/sign-in") { Headers = { Host = host } };

        Assert.Equal(expected, (int)(await browser.SendAsync(request, Ct)).StatusCode);
    }

    // AC-44: the browser itself refuses what would come from another server.
    [Fact]
    public async Task Everything_comes_from_this_server()
    {
        using var browser = await _site.SignedInAsync();
        foreach (var path in new[] { "/", "/sign-in" })
        {
            var answer = await browser.GetAsync(path, Ct);
            var policy = Assert.Single(answer.Headers.GetValues("Content-Security-Policy"));
            Assert.StartsWith("default-src 'self';", policy);
            Assert.Contains("frame-ancestors 'none'", policy);
            Assert.DoesNotContain("script-src", policy);
            Assert.DoesNotContain("http", policy);
        }
    }

    [Fact]
    public async Task An_unknown_address_says_so_and_no_more()
    {
        using var browser = _site.Browser();

        var answer = await browser.GetAsync("/nothing/here", Ct);

        Assert.Equal(HttpStatusCode.NotFound, answer.StatusCode);
        Assert.Contains("There is no page at this address", await answer.Content.ReadAsStringAsync(Ct));
    }

    // A new page is closed without anybody thinking of it. One that is open has to be added here on purpose.
    [Fact]
    public void Only_these_pages_are_open_without_signing_in()
    {
        using var browser = _site.Browser();
        var open = _site.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null || endpoint.Metadata.GetMetadata<IAuthorizeData>() is null)
            .Select(endpoint => "/" + endpoint.RoutePattern.RawText!.TrimStart('/'))
            .Where(path => !path.Contains('.') && !path.Contains(":file") && !path.StartsWith("/_")) // the files that pages need
            .Distinct().Order();

        Assert.Equal(["/error", "/not-found", "/sign-in", "/sign-in/renew", "/sign-out"], open);
    }

    public void Dispose() => _site.Dispose();

    private static string TargetOf(HttpResponseMessage answer)
    {
        Assert.Equal(HttpStatusCode.Redirect, answer.StatusCode);
        var target = answer.Headers.Location!;
        return target.IsAbsoluteUri ? target.PathAndQuery : target.OriginalString;
    }
}
