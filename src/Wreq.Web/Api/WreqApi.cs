using System.Net;
using System.Text.Json;

namespace Wreq.Web.Api;

/// <summary>The part of the wreq API the UI uses. Every method throws <see cref="WreqApiException"/> when it fails.</summary>
public interface IWreqApi
{
    Task<IReadOnlyList<Project>> GetProjectsAsync(CancellationToken ct = default);

    Task<ProjectWorkflow> GetWorkflowAsync(string projectKey, CancellationToken ct = default);

    Task<IReadOnlyList<Item>> GetItemsAsync(string projectKey, CancellationToken ct = default);

    Task<IReadOnlyList<Link>> GetLinksAsync(string projectKey, CancellationToken ct = default);
}

/// <summary>A failed request, with a message that can be shown to the user.</summary>
public sealed class WreqApiException(string message, HttpStatusCode? status = null, Exception? inner = null) : Exception(message, inner)
{
    /// <summary>Null when the API gave no answer.</summary>
    public HttpStatusCode? Status { get; } = status;
}

public sealed class WreqApi(HttpClient http) : IWreqApi
{
    public async Task<IReadOnlyList<Project>> GetProjectsAsync(CancellationToken ct = default) =>
        await GetAsync<List<Project>>("projects", ct);

    public Task<ProjectWorkflow> GetWorkflowAsync(string projectKey, CancellationToken ct = default) =>
        GetAsync<ProjectWorkflow>($"projects/{Uri.EscapeDataString(projectKey)}/workflow", ct);

    public async Task<IReadOnlyList<Item>> GetItemsAsync(string projectKey, CancellationToken ct = default) =>
        await GetAsync<List<Item>>($"projects/{Uri.EscapeDataString(projectKey)}/items", ct);

    public async Task<IReadOnlyList<Link>> GetLinksAsync(string projectKey, CancellationToken ct = default) =>
        await GetAsync<List<Link>>($"projects/{Uri.EscapeDataString(projectKey)}/links", ct);

    private async Task<T> GetAsync<T>(string path, CancellationToken ct)
    {
        try
        {
            using var response = await http.GetAsync(new Uri(path, UriKind.Relative), ct);
            if (!response.IsSuccessStatusCode)
            {
                throw new WreqApiException(await DescribeAsync(response, ct), response.StatusCode);
            }

            return await response.Content.ReadFromJsonAsync<T>(ct)
                ?? throw new WreqApiException("The API sent an empty answer.", response.StatusCode);
        }
        catch (HttpRequestException ex)
        {
            throw new WreqApiException($"Cannot reach the wreq API at {http.BaseAddress}. Is it running?", null, ex);
        }
        catch (JsonException ex)
        {
            throw new WreqApiException("The API sent an answer this page does not understand.", null, ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new WreqApiException($"The wreq API at {http.BaseAddress} did not answer in time.", null, ex);
        }
    }

    // Errors are problem details (RFC 9457); "detail" is written for people.
    private static async Task<string> DescribeAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var fallback = $"The API answered {(int)response.StatusCode} {response.ReasonPhrase}.";
        try
        {
            using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            return problem.RootElement.TryGetProperty("detail", out var detail) ? detail.GetString() ?? fallback : fallback;
        }
        catch (JsonException)
        {
            return fallback;
        }
    }
}
