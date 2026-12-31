namespace Wreq.Web.Api;

/// <summary>One version of a workflow.</summary>
public sealed record WorkflowRef(string Name, int Version);

public sealed record Project(string Key, string Name, WorkflowRef Workflow);

public interface IProjectApi
{
    Task<ApiResult<IReadOnlyList<Project>>> ListAsync(CancellationToken ct);

    Task<ApiResult<Project>> GetAsync(string key, CancellationToken ct);

    Task<ApiResult<Project>> CreateAsync(string key, string name, WorkflowRef workflow, CancellationToken ct);

    Task<ApiResult> DeleteAsync(string key, CancellationToken ct);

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

    public Task<ApiResult<IReadOnlyList<WorkflowRef>>> ListWorkflowsAsync(CancellationToken ct) =>
        api.ListAsync<WorkflowRef>("v1/workflows", ct);

    // The key can come from the address of the page, so it can be anything.
    private static string PathOf(string key) => $"v1/projects/{Uri.EscapeDataString(key)}";
}
