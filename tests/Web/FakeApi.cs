using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Wreq.Web.Api;

namespace Wreq.Web.Tests;

/// <summary>Stands in for the API: notes each request, and answers as the test says.</summary>
public sealed class FakeApi : HttpMessageHandler
{
    public static readonly Uri Address = new("http://wreq.test/base/");

    private readonly Queue<Func<CancellationToken, Task<HttpResponseMessage>>> _answers = new();

    /// <summary>Method, address, token and body of each request.</summary>
    public List<string> Requests { get; } = [];

    public ApiClient Client(TimeSpan? timeout = null) => new(
        new HttpClient(this) { BaseAddress = Address, Timeout = timeout ?? TimeSpan.FromSeconds(15) }, NullLogger<ApiClient>.Instance);

    public FakeApi Answer(HttpStatusCode status, string body = "", string type = "application/json")
    {
        _answers.Enqueue(_ => Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, type) }));
        return this;
    }

    public FakeApi Refuse(HttpStatusCode status, string body) => Answer(status, body, "application/problem+json");

    public FakeApi Fail(Func<CancellationToken, Task<HttpResponseMessage>> answer)
    {
        _answers.Enqueue(answer);
        return this;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var body = request.Content is null ? "" : " " + await request.Content.ReadAsStringAsync(ct);
        Requests.Add($"{request.Method} {request.RequestUri!.AbsoluteUri} {request.Headers.Authorization?.ToString() ?? "-"}{body}");
        return await _answers.Dequeue()(ct);
    }
}
