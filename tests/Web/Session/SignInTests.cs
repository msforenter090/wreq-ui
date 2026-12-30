using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.StaticAssets;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Wreq.Web.Api;
using Wreq.Web.Session;

namespace Wreq.Web.Tests.Session;

/// <summary>Signing in and out as the browser does it, with requests to the real program and the API mocked.</summary>
public sealed partial class SignInTests : IDisposable
{
    private const string Password = "a long password";

    private readonly IWreqApi _api = Substitute.For<IWreqApi>();
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _browser;

    public SignInTests()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.ConfigureTestServices(services => services.AddSingleton(_api)));
        _browser = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        _api.SignInAsync(SignedIn.Email, Password, Arg.Any<CancellationToken>()).Returns(new SignIn("secret-token", SignedIn.Ana));
        _api.SignInAsync(SignedIn.Email, Arg.Is<string>(p => p != Password), Arg.Any<CancellationToken>())
            .ThrowsAsync(new WreqApiException("The email address or the password is not right.", HttpStatusCode.Unauthorized));
    }

    public void Dispose()
    {
        _browser.Dispose();
        _factory.Dispose();
    }

    // AC-63
    [Fact]
    public async Task Every_page_leads_to_the_sign_in_and_from_there_to_what_was_asked_for()
    {
        var asked = await _browser.GetAsync("/projects/WREQ/items?item=1&q=a%26b");
        Assert.Equal(HttpStatusCode.Redirect, asked.StatusCode);
        Assert.StartsWith("/sign-in?ReturnUrl=", asked.Headers.Location!.PathAndQuery, StringComparison.Ordinal);
        Assert.Equal("/sign-in", (await _browser.GetAsync("/there/is/nothing")).Headers.Location!.AbsolutePath);

        var done = await SignInAsync(Password, asked.Headers.Location.PathAndQuery);

        Assert.Equal(HttpStatusCode.Redirect, done.StatusCode);
        Assert.EndsWith("/projects/WREQ/items?item=1&q=a%26b", done.Headers.Location!.OriginalString, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, (await _browser.GetAsync("/projects/WREQ/items?item=1&q=a%26b")).StatusCode);
        await _api.Received(1).SignInAsync(SignedIn.Email, Password, Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Only_signing_in_and_out_and_the_files_of_the_pages_are_open_to_everyone()
    {
        var open = _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is not null && e.Metadata.GetMetadata<StaticAssetDescriptor>() is null);

        Assert.Equal(["/sign-in", "/sign-in/renew", "/sign-out"], open.Select(e => "/" + e.RoutePattern.RawText!.Trim('/')).Distinct().Order());
    }

    // AC-64
    [Fact]
    public async Task A_refused_sign_in_is_explained_and_keeps_the_email_address_but_not_the_password()
    {
        var answer = await SignInAsync("wrong password");
        var page = await answer.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        Assert.Contains("The email address or the password is not right.", page, StringComparison.Ordinal);
        Assert.Contains($"value=\"{SignedIn.Email}\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("wrong password", page, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Redirect, (await _browser.GetAsync("/")).StatusCode);
    }

    // AC-67
    [Fact]
    public async Task The_browser_cannot_read_the_sign_in()
    {
        var cookie = Assert.Single((await SignInAsync(Password)).Headers.GetValues("Set-Cookie"), c => c.StartsWith("wreq-ui=", StringComparison.Ordinal));

        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("secret-token", cookie, StringComparison.Ordinal);
        Assert.DoesNotContain("secret-token", await _browser.GetStringAsync("/"), StringComparison.Ordinal);
    }

    // AC-68
    [Theory]
    [InlineData("/projects/WREQ?q=a", "/projects/WREQ?q=a")]
    [InlineData("https://evil.example/", "/")]
    [InlineData("//evil.example/", "/")]
    [InlineData("/\\evil.example/", "/")]
    [InlineData("/\t/evil.example/", "/")]
    [InlineData("projects", "/")]
    [InlineData("", "/")]
    [InlineData(null, "/")]
    public async Task Signing_in_never_leads_to_another_site(string? asked, string expected)
    {
        Assert.Equal(expected, SessionCookie.LocalAddress(asked));

        var location = (await SignInAsync(Password, "/sign-in?ReturnUrl=" + Uri.EscapeDataString(asked ?? ""))).Headers.Location!;
        Assert.Equal(expected, location.IsAbsoluteUri && location.Host == "localhost" ? location.PathAndQuery : location.OriginalString);
    }

    // AC-66
    [Fact]
    public async Task Signing_out_ends_the_sign_in_in_the_api_and_in_the_browser()
    {
        await SignInAsync(Password);
        var form = await FormAsync("/sign-in");

        var refused = await _browser.PostAsync("/sign-out", new FormUrlEncodedContent([])); // as another site could do it
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _browser.GetAsync("/")).StatusCode);

        var done = await _browser.PostAsync("/sign-out", new FormUrlEncodedContent([form]));
        Assert.Equal("/sign-in", done.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.Redirect, (await _browser.GetAsync("/")).StatusCode);
        await _api.Received(1).SignOutAsync("secret-token", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Signing_out_works_when_the_api_does_not()
    {
        await SignInAsync(Password);
        _api.SignOutAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).ThrowsAsync(new WreqApiException("Cannot reach the wreq API."));

        await _browser.PostAsync("/sign-out", new FormUrlEncodedContent([await FormAsync("/sign-in")]));

        Assert.Equal(HttpStatusCode.Redirect, (await _browser.GetAsync("/")).StatusCode);
    }

    // The page that has signed in again was drawn before that, so its "Sign out" is too.
    [Fact]
    public async Task A_page_that_has_signed_in_again_gets_a_new_cookie_and_can_still_sign_out()
    {
        await SignInAsync(Password);
        var form = await FormAsync("/sign-in");
        var code = _factory.Services.GetRequiredService<SignInHandover>().Add(new SignIn("newer-token", SignedIn.Ana).ToPrincipal(SignedIn.Email));

        Assert.Equal(HttpStatusCode.NoContent, (await _browser.PostAsJsonAsync(SessionCookie.RenewPath, new Renewal(code))).StatusCode);

        await _browser.PostAsync("/sign-out", new FormUrlEncodedContent([form]));
        await _api.Received(1).SignOutAsync("newer-token", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_new_cookie_needs_a_valid_code_sent_as_json()
    {
        var code = _factory.Services.GetRequiredService<SignInHandover>().Add(new SignIn("newer-token", SignedIn.Ana).ToPrincipal(SignedIn.Email));

        Assert.Equal(HttpStatusCode.BadRequest, (await _browser.PostAsJsonAsync(SessionCookie.RenewPath, new Renewal("guessed"))).StatusCode);

        // Browsers let other sites send text, but no JSON.
        await _browser.PostAsync(SessionCookie.RenewPath, new StringContent($$"""{"code":"{{code}}"}""", Encoding.UTF8, "text/plain"));
        Assert.Equal(HttpStatusCode.Redirect, (await _browser.GetAsync("/")).StatusCode);
    }

    private async Task<HttpResponseMessage> SignInAsync(string password, string address = "/sign-in") =>
        await _browser.PostAsync(address, new FormUrlEncodedContent(
            [await FormAsync(address), new("_handler", "sign-in"), new("email", SignedIn.Email), new("password", password)]));

    /// <summary>The hidden field that shows that a form comes from a page of this site.</summary>
    private async Task<KeyValuePair<string, string>> FormAsync(string address) =>
        new("__RequestVerificationToken", FormToken().Match(await _browser.GetStringAsync(address)).Groups[1].Value);

    [GeneratedRegex("name=\"__RequestVerificationToken\" value=\"([^\"]+)\"")]
    private static partial Regex FormToken();
}
