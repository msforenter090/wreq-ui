namespace Wreq.Web.Api;

/// <summary>One version of a workflow.</summary>
public sealed record WorkflowRef(string Name, int Version);

public sealed record Project(string Key, string Name, WorkflowRef Workflow);

/// <summary>What the items of a project can be, and how they can be linked. Everything is in the order of the workflow file.</summary>
public sealed record Workflow(IReadOnlyList<ItemType> ItemTypes, IReadOnlyList<LinkType> LinkTypes);

/// <param name="Prefix">What the numbers of its items start with, such as <c>REQ</c>.</param>
/// <param name="Statuses">Every status that its items can have.</param>
public sealed record ItemType(string Name, string Prefix, IReadOnlyList<Field> Fields, IReadOnlyList<string> Statuses);

public sealed record Field(string Name, string Type)
{
    /// <summary>A text with formatting, and not only one line or a value.</summary>
    public bool IsMarkdown => Type == "markdown";
}

/// <param name="Required">Every item of the type <paramref name="From"/> needs such a link.</param>
public sealed record LinkType(string Name, string From, string To, bool Required);

public interface IProjectApi
{
    Task<ApiResult<IReadOnlyList<Project>>> ListAsync(CancellationToken ct);

    Task<ApiResult<Project>> GetAsync(string key, CancellationToken ct);

    Task<ApiResult<Project>> CreateAsync(string key, string name, WorkflowRef workflow, CancellationToken ct);

    Task<ApiResult> DeleteAsync(string key, CancellationToken ct);

    /// <summary>The version of the workflow that the project keeps.</summary>
    Task<ApiResult<Workflow>> GetWorkflowAsync(string key, CancellationToken ct);

    /// <summary>Every version of every workflow.</summary>
    Task<ApiResult<IReadOnlyList<WorkflowRef>>> ListWorkflowsAsync(CancellationToken ct);
}

public sealed class ProjectApi(ApiConnection api) : IProjectApi
{
    public Task<ApiResult<IReadOnlyList<Project>>> ListAsync(CancellationToken ct) => api.ListAsync<Project>("v1/projects", ct);

    public Task<ApiResult<Project>> GetAsync(string key, CancellationToken ct) => api.GetAsync<Project>(PathOf(key), ct);

    public Task<ApiResult<Project>> CreateAsync(string key, string name, WorkflowRef workflow, CancellationToken ct) =>
        api.PostAsync<Project>("v1/projects", new { key, name, workflow }, ct);

    public Task<ApiResult> DeleteAsync(string key, CancellationToken ct) => api.DeleteAsync(PathOf(key), ct);

    public Task<ApiResult<Workflow>> GetWorkflowAsync(string key, CancellationToken ct) =>
        api.GetAsync<Workflow>($"{PathOf(key)}/workflow", ct);

    public Task<ApiResult<IReadOnlyList<WorkflowRef>>> ListWorkflowsAsync(CancellationToken ct) =>
        api.ListAsync<WorkflowRef>("v1/workflows", ct);

    // The key can come from the address of the page, so it can be anything.
    internal static string PathOf(string key) => $"v1/projects/{Uri.EscapeDataString(key)}";
}
