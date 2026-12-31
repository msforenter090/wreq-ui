using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Wreq.Web.Api;

namespace Wreq.Web.Tests;

/// <summary>The whole program, with an API that a test decides about.</summary>
public sealed class Site : WebApplicationFactory<Program>
{
    public const string Token = "wreq_the-token-of-ana";

    public ISignInApi Api { get; } = Substitute.For<ISignInApi>();

    public Site()
    {
        Api.SignInAsync("ana@example.org", "right", Arg.Any<CancellationToken>())
            .Returns(new SignedIn(Token, new SignedInUser(Guid.NewGuid(), "Ana")));
        Api.GetAccountAsync(Token, Arg.Any<CancellationToken>()).Returns(new Account(Guid.NewGuid(), "Ana", "ana@example.org"));
        Api.SignOutAsync(Token, Arg.Any<CancellationToken>()).Returns(ApiResult.Success);
    }

    /// <summary>A browser that keeps cookies, but does not follow a redirect by itself.</summary>
    public HttpClient Browser() => CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    public async Task<HttpClient> SignedInAsync()
    {
        var browser = Browser();
        await SendSignInAsync(browser, "/sign-in");
        return browser;
    }

    public static Task<HttpResponseMessage> SendSignInAsync(HttpClient browser, string address, string password = "right") =>
        browser.PostAsync(
            address,
            new FormUrlEncodedContent([new("_handler", "sign-in"), new("Email", "ana@example.org"), new("Password", password)]),
            TestContext.Current.CancellationToken);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureLogging(logging => logging.ClearProviders());
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton(Api);

            // Otherwise the keys of the tests would be stored beside those of the person who runs them.
            services.AddDataProtection().UseEphemeralDataProtectionProvider();
        });
    }
}
