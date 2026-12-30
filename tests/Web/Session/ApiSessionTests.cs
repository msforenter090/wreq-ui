using System.Net;
using Microsoft.JSInterop;
using NSubstitute;
using Wreq.Web.Api;
using Wreq.Web.Session;

namespace Wreq.Web.Tests.Session;

/// <summary>What happens to requests when the API no longer accepts the sign-in.</summary>
public class ApiSessionTests
{
    // Requests that wait for a sign-in would otherwise wait for ever when something is wrong.
    private const int Limit = 5000;

    private readonly StubApi _handler = new() { Answer = (_, token) => token == "new-token" ? (HttpStatusCode.OK, "[]") : (HttpStatusCode.Unauthorized, "") };
    private readonly IJSRuntime _js = Substitute.For<IJSRuntime>();
    private readonly SignInHandover _handover = new(TimeProvider.System);
    private readonly ApiSession _session;
    private readonly WreqApi _api;

    public ApiSessionTests()
    {
        _session = SignedIn.Session("old-token", _js, _handover);
        _api = new WreqApi(new HttpClient(_handler) { BaseAddress = new Uri("http://api.test/") }, _session);
    }

    // AC-65
    [Fact(Timeout = Limit)]
    public async Task Requests_wait_for_the_new_sign_in_and_are_then_sent_once_more()
    {
        var changes = 0;
        _session.Changed += () => changes++;
        var (projects, workflows) = (_api.GetProjectsAsync(), _api.GetWorkflowsAsync());
        Assert.True(_session.HasEnded);
        Assert.False(projects.IsCompleted);
        Assert.Equal(1, changes); // one box, however many requests

        await _session.RenewAsync(new SignIn("new-token", SignedIn.Ana));

        Assert.Empty(await projects);
        Assert.Empty(await workflows);
        Assert.False(_session.HasEnded);
        Assert.Equal(["old-token", "old-token", "new-token", "new-token"], _handler.Tokens);
        await _api.GetProjectsAsync();
        Assert.Equal("new-token", _handler.Tokens[^1]);
    }

    [Fact(Timeout = Limit)]
    public async Task The_browser_fetches_a_cookie_for_the_new_sign_in_with_a_code()
    {
        await _session.RenewAsync(new SignIn("new-token", SignedIn.Ana));

        var call = Assert.Single(_js.ReceivedCalls());
        Assert.Equal("fetch", call.GetArguments()[0]);
        Assert.DoesNotContain("new-token", System.Text.Json.JsonSerializer.Serialize(call.GetArguments()[^1]), StringComparison.Ordinal);
    }

    [Fact(Timeout = Limit)]
    public async Task A_browser_that_refuses_the_cookie_does_not_stop_the_page()
    {
        var session = SignedIn.Session("old-token", new RefusingBrowser());

        await session.RenewAsync(new SignIn("new-token", SignedIn.Ana));

        Assert.Equal("new-token", await session.GetTokenAsync());
    }

    [Fact(Timeout = Limit)]
    public async Task Without_signing_in_again_the_request_fails_and_the_next_one_asks_again()
    {
        var projects = _api.GetProjectsAsync();
        _session.GiveUp();

        var error = await Assert.ThrowsAsync<WreqApiException>(() => projects);
        Assert.Equal(("You are no longer signed in.", HttpStatusCode.Unauthorized), (error.Message, error.Status));
        Assert.False(_session.HasEnded);

        projects = _api.GetProjectsAsync();
        Assert.True(_session.HasEnded);
        _session.GiveUp();
        await Assert.ThrowsAsync<WreqApiException>(() => projects);
    }

    // A slow request can come back refused when the user has already signed in again because of another one.
    [Fact(Timeout = Limit)]
    public async Task A_request_refused_with_an_older_token_does_not_ask_again()
    {
        await _session.RenewAsync(new SignIn("new-token", SignedIn.Ana));

        Assert.True(await _session.WaitForSignInAsync("old-token"));
        Assert.False(_session.HasEnded);
    }

    // "Your sign-in has ended" would be wrong there: it is the password that is wrong.
    [Fact(Timeout = Limit)]
    public async Task A_refused_sign_in_does_not_wait_for_another_one()
    {
        var error = await Assert.ThrowsAsync<WreqApiException>(() => _api.SignInAsync(SignedIn.Email, "wrong"));

        Assert.Equal(HttpStatusCode.Unauthorized, error.Status);
        Assert.False(_session.HasEnded);
    }

    private sealed class RefusingBrowser : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => throw new JSException("blocked");

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => throw new JSException("blocked");
    }
}
