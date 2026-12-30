using System.Net;
using System.Text;

namespace Wreq.Web.Tests;

/// <summary>Stands in for the wreq API: the same answer to everything, or whatever <see cref="Answer"/> gives.</summary>
internal sealed class StubApi : HttpMessageHandler
{
    public string Body { get; set; } = "";

    public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

    public Exception? Failure { get; set; }

    /// <summary>Status and body for a request (method and path) with a token.</summary>
    public Func<string, string?, (HttpStatusCode Status, string Body)>? Answer { get; set; }

    public List<string> Requests { get; } = [];

    /// <summary>Method, path and body of each request.</summary>
    public List<string> Sent { get; } = [];

    /// <summary>The token of each request, null without one.</summary>
    public List<string?> Tokens { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var token = request.Headers.Authorization is { Scheme: "Bearer" } bearer ? bearer.Parameter : null;
        Requests.Add(request.RequestUri!.AbsoluteUri);
        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
        Sent.Add($"{request.Method} {request.RequestUri.AbsolutePath} {body}");
        Tokens.Add(token);
        if (Failure is not null)
        {
            throw Failure;
        }

        var (status, answer) = Answer?.Invoke($"{request.Method} {request.RequestUri.AbsolutePath}", token) ?? (Status, Body);
        return new HttpResponseMessage(status) { Content = new StringContent(answer, Encoding.UTF8, "application/json") };
    }
}
