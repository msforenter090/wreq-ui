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
}

public sealed class LinkApi(ApiConnection api) : ILinkApi
{
    public Task<ApiResult<IReadOnlyList<Link>>> ListAsync(string project, CancellationToken ct) =>
        api.ListAsync<Link>($"{ProjectApi.PathOf(project)}/links", ct);
}
