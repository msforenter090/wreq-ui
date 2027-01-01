namespace Wreq.Web.Api;

/// <param name="From">The item that depends on the other one.</param>
/// <param name="Suspect">The target has changed since somebody last looked at the link, so it may not fit any more.</param>
/// <param name="ReviewedVersion">The version of the target that somebody last looked at.</param>
public sealed record Link(Guid Id, string Type, LinkEnd From, LinkEnd To, bool Suspect, int ReviewedVersion);

/// <param name="Version">The current version of the item.</param>
public sealed record LinkEnd(Guid Id, int Version);

public interface ILinkApi
{
    /// <summary>All links of a project, oldest first.</summary>
    Task<ApiResult<IReadOnlyList<Link>>> ListAsync(string project, CancellationToken ct);

    /// <param name="from">The item that depends on the other one.</param>
    Task<ApiResult> CreateAsync(string project, string type, Guid from, Guid to, CancellationToken ct);

    Task<ApiResult> RemoveAsync(string project, Guid link, CancellationToken ct);

    /// <summary>Says that a link still fits.</summary>
    /// <param name="version">The version of the target that the user has seen. When there is a newer one, nothing is stored.</param>
    Task<ApiResult> ReviewAsync(string project, Guid link, int version, CancellationToken ct);
}

public sealed class LinkApi(ApiConnection api) : ILinkApi
{
    public Task<ApiResult<IReadOnlyList<Link>>> ListAsync(string project, CancellationToken ct) =>
        api.ListAsync<Link>($"{ProjectApi.PathOf(project)}/links", ct);

    public async Task<ApiResult> CreateAsync(string project, string type, Guid from, Guid to, CancellationToken ct) =>
        await api.PostAsync<Link>($"{ProjectApi.PathOf(project)}/links", new { type, from, to }, ct);

    public Task<ApiResult> RemoveAsync(string project, Guid link, CancellationToken ct) =>
        api.DeleteAsync($"{ProjectApi.PathOf(project)}/links/{link}", ct);

    public Task<ApiResult> ReviewAsync(string project, Guid link, int version, CancellationToken ct) =>
        api.PutAsync($"{ProjectApi.PathOf(project)}/links/{link}/review", new { version }, ct);
}
