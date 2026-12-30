using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Wreq.Web.Session;

namespace Wreq.Web.Api;

/// <summary>The part of the wreq API the UI uses. Every method throws <see cref="WreqApiException"/> when it fails.</summary>
public interface IWreqApi
{
    /// <summary>Fails with <see cref="HttpStatusCode.Unauthorized"/> when the address or the password is wrong.</summary>
    Task<SignIn> SignInAsync(string email, string password, CancellationToken ct = default);

    /// <summary>Ends the sign-in this token belongs to.</summary>
    Task SignOutAsync(string token, CancellationToken ct = default);

    /// <summary>Ends all sign-ins of the user, also the one of this page.</summary>
    Task ChangePasswordAsync(PasswordChange change, CancellationToken ct = default);

    /// <summary>The user's tokens for AI agents, oldest first, also those that have ended.</summary>
    Task<IReadOnlyList<AgentToken>> GetTokensAsync(CancellationToken ct = default);

    Task<NewAgentToken> CreateTokenAsync(NewToken token, CancellationToken ct = default);

    Task WithdrawTokenAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<Project>> GetProjectsAsync(CancellationToken ct = default);

    /// <summary>Fails with the code <c>project.keyTaken</c> when another project has the key.</summary>
    Task<Project> CreateProjectAsync(NewProject project, CancellationToken ct = default);

    /// <summary>Deletes the project with its items, their versions and links, for good.</summary>
    Task DeleteProjectAsync(string projectKey, CancellationToken ct = default);

    /// <summary>All versions of all stored workflows.</summary>
    Task<IReadOnlyList<WorkflowReference>> GetWorkflowsAsync(CancellationToken ct = default);

    Task<ProjectWorkflow> GetWorkflowAsync(string projectKey, CancellationToken ct = default);

    Task<IReadOnlyList<Item>> GetItemsAsync(string projectKey, CancellationToken ct = default);

    Task<IReadOnlyList<Link>> GetLinksAsync(string projectKey, CancellationToken ct = default);

    Task<Item> GetItemAsync(string projectKey, Guid id, CancellationToken ct = default);

    /// <summary>Stores an item together with its links, or neither.</summary>
    Task<Item> CreateItemAsync(string projectKey, NewItem item, CancellationToken ct = default);

    /// <summary>Fails with <see cref="HttpStatusCode.Conflict"/> when the item is no longer at the revision the change is based on.</summary>
    Task<Item> UpdateItemAsync(string projectKey, Guid id, ItemChange change, CancellationToken ct = default);

    /// <inheritdoc cref="UpdateItemAsync"/>
    Task<Item> SetStatusAsync(string projectKey, Guid id, StatusChange change, CancellationToken ct = default);

    /// <summary>The versions of an item, oldest first.</summary>
    Task<IReadOnlyList<VersionSummary>> GetVersionsAsync(string projectKey, Guid id, CancellationToken ct = default);

    Task<ItemVersion> GetVersionAsync(string projectKey, Guid id, int version, CancellationToken ct = default);

    Task<Link> CreateLinkAsync(string projectKey, NewLink link, CancellationToken ct = default);

    /// <summary>
    /// Confirms that a link still fits. Fails with <see cref="HttpStatusCode.Conflict"/> when the target is no longer at the
    /// version that was seen, or is in its initial status.
    /// </summary>
    Task<Link> ReviewLinkAsync(string projectKey, Guid id, LinkReview review, CancellationToken ct = default);

    /// <summary>Fails with the code <c>link.required</c> when the item needs a link of this type and has no other.</summary>
    Task RemoveLinkAsync(string projectKey, Guid id, CancellationToken ct = default);
}

/// <summary>A failed request, with a message that can be shown to the user.</summary>
public sealed class WreqApiException(string message, HttpStatusCode? status = null, Exception? inner = null) : Exception(message, inner)
{
    /// <summary>Null when the API gave no answer.</summary>
    public HttpStatusCode? Status { get; } = status;

    /// <summary>What went wrong in the API's own terms, e.g. <c>link.required</c>.</summary>
    public string? Code { get; init; }

    /// <summary>What is wrong with the values that were sent, by where they are: <c>path</c>, <c>fields.title</c>, <c>links.verifies[0]</c>.</summary>
    public IReadOnlyDictionary<string, string[]> Errors { get; init; } = new Dictionary<string, string[]>();
}

public sealed class WreqApi(HttpClient http, ApiSession session) : IWreqApi
{
    public Task<SignIn> SignInAsync(string email, string password, CancellationToken ct = default) =>
        SendOnceAsync(HttpMethod.Post, "sign-in", new { email, password }, null, ReadAsync<SignIn>, ct);

    public Task SignOutAsync(string token, CancellationToken ct = default) =>
        SendOnceAsync(HttpMethod.Post, "sign-out", null, token, Nothing, ct);

    public Task ChangePasswordAsync(PasswordChange change, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Put, "account/password", change, Nothing, ct);

    public async Task<IReadOnlyList<AgentToken>> GetTokensAsync(CancellationToken ct = default) =>
        await GetAsync<List<AgentToken>>("account/tokens", ct);

    public Task<NewAgentToken> CreateTokenAsync(NewToken token, CancellationToken ct = default) =>
        SendAsync<NewAgentToken>(HttpMethod.Post, "account/tokens", token, ct);

    public Task WithdrawTokenAsync(Guid id, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Delete, $"account/tokens/{id}", null, Nothing, ct);

    public async Task<IReadOnlyList<Project>> GetProjectsAsync(CancellationToken ct = default) =>
        await GetAsync<List<Project>>("projects", ct);

    public Task<Project> CreateProjectAsync(NewProject project, CancellationToken ct = default) =>
        SendAsync<Project>(HttpMethod.Post, "projects", project, ct);

    public Task DeleteProjectAsync(string projectKey, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Delete, $"projects/{Uri.EscapeDataString(projectKey)}", null, Nothing, ct);

    public async Task<IReadOnlyList<WorkflowReference>> GetWorkflowsAsync(CancellationToken ct = default) =>
        await GetAsync<List<WorkflowReference>>("workflows", ct);

    public Task<ProjectWorkflow> GetWorkflowAsync(string projectKey, CancellationToken ct = default) =>
        GetAsync<ProjectWorkflow>($"projects/{Uri.EscapeDataString(projectKey)}/workflow", ct);

    public async Task<IReadOnlyList<Item>> GetItemsAsync(string projectKey, CancellationToken ct = default) =>
        await GetAsync<List<Item>>($"projects/{Uri.EscapeDataString(projectKey)}/items", ct);

    public async Task<IReadOnlyList<Link>> GetLinksAsync(string projectKey, CancellationToken ct = default) =>
        await GetAsync<List<Link>>($"projects/{Uri.EscapeDataString(projectKey)}/links", ct);

    public Task<Item> GetItemAsync(string projectKey, Guid id, CancellationToken ct = default) =>
        GetAsync<Item>(ItemPath(projectKey, id), ct);

    public Task<Item> CreateItemAsync(string projectKey, NewItem item, CancellationToken ct = default) =>
        SendAsync<Item>(HttpMethod.Post, $"projects/{Uri.EscapeDataString(projectKey)}/items", item, ct);

    public Task<Item> UpdateItemAsync(string projectKey, Guid id, ItemChange change, CancellationToken ct = default) =>
        SendAsync<Item>(HttpMethod.Put, ItemPath(projectKey, id), change, ct);

    public Task<Item> SetStatusAsync(string projectKey, Guid id, StatusChange change, CancellationToken ct = default) =>
        SendAsync<Item>(HttpMethod.Put, $"{ItemPath(projectKey, id)}/status", change, ct);

    public async Task<IReadOnlyList<VersionSummary>> GetVersionsAsync(string projectKey, Guid id, CancellationToken ct = default) =>
        await GetAsync<List<VersionSummary>>($"{ItemPath(projectKey, id)}/versions", ct);

    public Task<ItemVersion> GetVersionAsync(string projectKey, Guid id, int version, CancellationToken ct = default) =>
        GetAsync<ItemVersion>(string.Create(CultureInfo.InvariantCulture, $"{ItemPath(projectKey, id)}/versions/{version}"), ct);

    public Task<Link> ReviewLinkAsync(string projectKey, Guid id, LinkReview review, CancellationToken ct = default) =>
        SendAsync<Link>(HttpMethod.Put, $"projects/{Uri.EscapeDataString(projectKey)}/links/{id}/review", review, ct);

    public Task<Link> CreateLinkAsync(string projectKey, NewLink link, CancellationToken ct = default) =>
        SendAsync<Link>(HttpMethod.Post, $"projects/{Uri.EscapeDataString(projectKey)}/links", link, ct);

    public Task RemoveLinkAsync(string projectKey, Guid id, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Delete, $"projects/{Uri.EscapeDataString(projectKey)}/links/{id}", null, Nothing, ct);

    private static string ItemPath(string projectKey, Guid id) => $"projects/{Uri.EscapeDataString(projectKey)}/items/{id}";

    private Task<T> GetAsync<T>(string path, CancellationToken ct) => SendAsync<T>(HttpMethod.Get, path, null, ct);

    private Task<T> SendAsync<T>(HttpMethod method, string path, object? body, CancellationToken ct) =>
        SendAsync(method, path, body, ReadAsync<T>, ct);

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response, CancellationToken ct) =>
        await response.Content.ReadFromJsonAsync<T>(ct) ?? throw new WreqApiException("The API sent an empty answer.", response.StatusCode);

    private static Task<bool> Nothing(HttpResponseMessage response, CancellationToken ct) => Task.FromResult(true);

    // When the sign-in has ended, the request waits until the user has signed in again and is sent once more.
    private async Task<T> SendAsync<T>(
        HttpMethod method, string path, object? body, Func<HttpResponseMessage, CancellationToken, Task<T>> read, CancellationToken ct)
    {
        while (true)
        {
            var token = await session.GetTokenAsync();
            try
            {
                return await SendOnceAsync(method, path, body, token, read, ct);
            }
            catch (WreqApiException ex) when (ex.Status == HttpStatusCode.Unauthorized)
            {
                if (!await session.WaitForSignInAsync(token).WaitAsync(ct))
                {
                    throw new WreqApiException("You are no longer signed in.", ex.Status, ex);
                }
            }
        }
    }

    private async Task<T> SendOnceAsync<T>(
        HttpMethod method, string path, object? body, string? token, Func<HttpResponseMessage, CancellationToken, Task<T>> read, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative));
            request.Content = body is null ? null : JsonContent.Create(body, body.GetType());
            request.Headers.Authorization = token is null ? null : new AuthenticationHeaderValue("Bearer", token);
            using var response = await http.SendAsync(request, ct);
            return response.IsSuccessStatusCode ? await read(response, ct) : throw await FailureAsync(response, ct);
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

    // Errors are problem details (RFC 9457): "detail" is written for people, and refused values come as "errors" with a title.
    private static async Task<WreqApiException> FailureAsync(HttpResponseMessage response, CancellationToken ct)
    {
        Problem? problem = null;
        try
        {
            problem = JsonSerializer.Deserialize<Problem>(await response.Content.ReadAsStringAsync(ct), JsonSerializerOptions.Web);
        }
        catch (JsonException)
        {
            // Not from the API itself; the status says enough.
        }

        var message = problem?.Detail ?? (problem?.Errors is null ? null : problem.Title);
        return new WreqApiException(message ?? $"The API answered {(int)response.StatusCode} {response.ReasonPhrase}.", response.StatusCode)
        {
            Code = problem?.Code,
            Errors = problem?.Errors ?? [],
        };
    }

    private sealed record Problem(string? Title, string? Detail, string? Code, Dictionary<string, string[]>? Errors);
}
