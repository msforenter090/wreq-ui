using System.Net;
using Wreq.Web.Api;

namespace Wreq.Web.Tests.Api;

public sealed class ApiClientTests
{
    private readonly FakeApi _api = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // AC-38
    [Fact]
    public async Task A_request_goes_to_the_address_of_the_API_with_the_token_of_the_user()
    {
        _api.Answer(HttpStatusCode.Created, """{ "key": "SHOP", "name": "Web shop", "workflow": { "name": "wreq", "version": 2 }, "new": true }""");

        var result = await _api.Client().SendAsync<Project>(HttpMethod.Post, "v1/projects", "secret", new { key = "SHOP" }, Ct);

        Assert.Equal(new Project("SHOP", "Web shop", new WorkflowRef("wreq", 2)), result.Value);
        Assert.Equal(["""POST http://wreq.test/base/v1/projects Bearer secret {"key":"SHOP"}"""], _api.Requests);
    }

    [Theory]
    [InlineData(400, ApiErrorKind.Refused)]
    [InlineData(409, ApiErrorKind.Refused)]
    [InlineData(429, ApiErrorKind.Refused)]
    [InlineData(401, ApiErrorKind.NotSignedIn)]
    [InlineData(404, ApiErrorKind.NotFound)]
    [InlineData(500, ApiErrorKind.NoAnswer)]
    public async Task A_refusal_has_the_words_of_the_API(int status, ApiErrorKind kind)
    {
        _api.Refuse((HttpStatusCode)status, """{ "title": "Short", "detail": "In full.", "code": "some.code", "status": 1 }""");

        Assert.Equal(new ApiError(kind, "In full.", "some.code"), (await SendAsync()).Error);
    }

    [Fact]
    public async Task What_is_wrong_with_single_fields_is_kept_apart()
    {
        _api.Refuse(HttpStatusCode.BadRequest, """{ "title": "Not created.", "errors": { "key": ["Taken.", "Too long."], "name": ["Required."] } }""");

        var error = (await SendAsync()).Error!;

        Assert.Equal("Not created.", error.Message);
        Assert.Equal(["Taken.", "Too long."], error.Fields!["key"]);
        Assert.Equal(["Required."], error.Fields["name"]);
    }

    // AC-42
    [Fact]
    public async Task An_API_that_does_not_run_is_no_exception()
    {
        _api.Fail(_ => throw new HttpRequestException("Connection refused"));

        Assert.Equal(new ApiError(ApiErrorKind.NoAnswer, "wreq cannot be reached at http://wreq.test/base/. Is it running?"), (await SendAsync()).Error);
    }

    [Fact]
    public async Task An_API_that_is_too_slow_is_no_exception()
    {
        _api.Fail(Never);

        var result = await _api.Client(TimeSpan.FromMilliseconds(50)).SendAsync<Project>(HttpMethod.Get, "v1/projects/A", "secret", null, Ct);

        Assert.Equal(ApiErrorKind.NoAnswer, result.Error!.Kind);
        Assert.Contains("did not answer within", result.Error.Message);
    }

    // The page was closed: that is not a failure of the API, and nobody is there to read about it.
    [Fact]
    public async Task A_request_that_nobody_waits_for_ends()
    {
        _api.Fail(Never);
        using var closed = new CancellationTokenSource(50);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _api.Client().SendAsync<Project>(HttpMethod.Get, "v1/projects/A", "secret", null, closed.Token));
    }

    [Theory]
    [InlineData(200, "<html>", "text/html")]
    [InlineData(200, "{ \"key\": \"SHOP\" }", "application/json")]
    [InlineData(200, "{ \"key\": \"SHOP\", \"name\": null, \"workflow\": { \"name\": \"wreq\", \"version\": 2 } }", "application/json")]
    [InlineData(502, "<html>", "text/html")]
    [InlineData(404, "", "text/plain")]
    public async Task An_answer_of_something_else_is_no_exception(int status, string body, string type)
    {
        _api.Answer((HttpStatusCode)status, body, type);

        var error = (await SendAsync()).Error!;

        Assert.Equal(ApiErrorKind.NoAnswer, error.Kind);
        Assert.Contains("does not understand", error.Message);
    }

    private Task<ApiResult<Project>> SendAsync() => _api.Client().SendAsync<Project>(HttpMethod.Get, "v1/projects/A", "secret", null, Ct);

    private static async Task<HttpResponseMessage> Never(CancellationToken ct)
    {
        await Task.Delay(Timeout.Infinite, ct);
        throw new InvalidOperationException();
    }
}
