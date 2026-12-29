using System.Net;
using Wreq.Web.Api;

namespace Wreq.Web.Tests.Api;

public class WreqApiTests
{
    private readonly StubHandler _handler = new();

    private WreqApi Api => new(new HttpClient(_handler) { BaseAddress = new Uri("http://api.test/") });

    [Fact]
    public async Task Items_are_read_with_text_and_number_fields()
    {
        _handler.Body = """
            [{"id":"8023f4df-db9f-47fa-9a0f-4ac941514dc9","type":"requirement","path":"~/a","version":2,"revision":5,"status":"approved",
              "fields":{"title":"Search","estimate":3},"createdAtUtc":"2026-12-29T15:24:42.082Z","createdBy":"someone",
              "updatedAtUtc":"2026-12-29T15:24:42.082Z","updatedBy":"someone"}]
            """;

        var item = Assert.Single(await Api.GetItemsAsync("WREQ"));

        Assert.Equal("Search", item.Title);
        Assert.Equal("3", item.Text("estimate"));
        Assert.Null(item.Text("text"));
        Assert.Equal(["http://api.test/projects/WREQ/items"], _handler.Requests);
    }

    [Fact]
    public async Task Each_method_calls_its_endpoint_once_with_the_key_escaped()
    {
        _handler.Body = "[]";
        await Api.GetProjectsAsync();
        await Api.GetLinksAsync("A/B");
        _handler.Body = """{"name":"default","version":1,"definition":{"itemTypes":[],"linkTypes":[]}}""";
        await Api.GetWorkflowAsync("A/B");

        Assert.Equal(
            ["http://api.test/projects", "http://api.test/projects/A%2FB/links", "http://api.test/projects/A%2FB/workflow"],
            _handler.Requests);
    }

    [Fact]
    public async Task A_problem_response_becomes_its_detail()
    {
        _handler.Status = HttpStatusCode.NotFound;
        _handler.Body = """{"title":"Not found","status":404,"detail":"There is no project NOPE."}""";

        var error = await Assert.ThrowsAsync<WreqApiException>(() => Api.GetItemsAsync("NOPE"));

        Assert.Equal("There is no project NOPE.", error.Message);
        Assert.Equal(HttpStatusCode.NotFound, error.Status);
    }

    [Fact]
    public async Task Other_failures_get_a_readable_message()
    {
        _handler.Status = HttpStatusCode.BadGateway;
        _handler.Body = "<html>";
        Assert.Contains("502", (await Assert.ThrowsAsync<WreqApiException>(() => Api.GetProjectsAsync())).Message, StringComparison.Ordinal);

        _handler.Status = HttpStatusCode.OK;
        Assert.Contains("does not understand", (await Assert.ThrowsAsync<WreqApiException>(() => Api.GetProjectsAsync())).Message, StringComparison.Ordinal);

        _handler.Failure = new HttpRequestException("refused");
        var error = await Assert.ThrowsAsync<WreqApiException>(() => Api.GetProjectsAsync());
        Assert.Equal("Cannot reach the wreq API at http://api.test/. Is it running?", error.Message);
        Assert.Null(error.Status);
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        public string Body { get; set; } = "";

        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        public Exception? Failure { get; set; }

        public List<string> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!.AbsoluteUri);
            return Failure is null
                ? Task.FromResult(new HttpResponseMessage(Status) { Content = new StringContent(Body, System.Text.Encoding.UTF8, "application/json") })
                : Task.FromException<HttpResponseMessage>(Failure);
        }
    }
}
