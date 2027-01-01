namespace Wreq.Web.Api;

/// <summary>One version of a workflow.</summary>
public sealed record WorkflowRef(string Name, int Version);

public sealed record Project(string Key, string Name, WorkflowRef Workflow);

/// <summary>
/// What the items of a project can be, how they can be linked, and how they get approved. Everything is in the order of the
/// workflow file.
/// </summary>
/// <param name="Flow">The changes of the status that are possible, the same for every item.</param>
public sealed record Workflow(IReadOnlyList<FlowStep> Flow, IReadOnlyList<ItemType> ItemTypes, IReadOnlyList<LinkType> LinkTypes)
{
    /// <summary>The statuses that can follow this one. There are none when it is the end.</summary>
    public IReadOnlyList<string> NextOf(string status) => [.. Flow.Where(step => step.From == status).Select(step => step.To)];
}

public sealed record FlowStep(string From, string To);

/// <param name="Prefix">What the numbers of its items start with, such as <c>REQ</c>.</param>
public sealed record ItemType(string Name, string Kind, string Prefix, IReadOnlyList<Field> Fields)
{
    /// <summary>Its items are mostly one long text.</summary>
    public bool IsDocument => Kind == "document";
}

/// <param name="Values">What can be chosen, when the field is a list.</param>
/// <param name="Min">The least that a whole number can be. Null when there is no limit.</param>
public sealed record Field(string Name, string Type, bool Required, IReadOnlyList<string> Values, long? Min, long? Max)
{
    /// <summary>A text with formatting, and not only one line or a value.</summary>
    public bool IsMarkdown => Type == "markdown";

    public bool IsList => Type == "enum";

    public bool IsWholeNumber => Type == "integer";
}

/// <param name="SuspectOnChange">A new version of the target puts the link in doubt.</param>
/// <param name="Required">Every item of the type <paramref name="From"/> needs such a link.</param>
public sealed record LinkType(string Name, string From, string To, bool SuspectOnChange, bool Required);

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
