using System.Text.Json;

namespace Wreq.Web.Api;

/// <summary>Who has done something. It can be somebody who does not use wreq any more.</summary>
public sealed record Author(string Name);

/// <param name="Status">The one it has now, or had when the next version was made.</param>
public sealed record ItemVersion(int Version, string Status, DateTime CreatedAtUtc, Author CreatedBy);

/// <param name="Fields">The fields that have a value in this version, as in an <see cref="Item"/>.</param>
public sealed record VersionContent(int Version, IReadOnlyDictionary<string, JsonElement> Fields);

public sealed record StatusChange(int Version, string From, string To, DateTime ChangedAtUtc, Author ChangedBy);

/// <summary>What an item was before.</summary>
public interface IHistoryApi
{
    /// <summary>All versions of an item, oldest first.</summary>
    Task<ApiResult<IReadOnlyList<ItemVersion>>> ListVersionsAsync(string project, Guid item, CancellationToken ct);

    Task<ApiResult<VersionContent>> GetVersionAsync(string project, Guid item, int version, CancellationToken ct);

    /// <summary>The changes of the status of all versions, oldest first.</summary>
    Task<ApiResult<IReadOnlyList<StatusChange>>> ListStatusChangesAsync(string project, Guid item, CancellationToken ct);
}

public sealed class HistoryApi(ApiConnection api) : IHistoryApi
{
    public Task<ApiResult<IReadOnlyList<ItemVersion>>> ListVersionsAsync(string project, Guid item, CancellationToken ct) =>
        api.ListAsync<ItemVersion>($"{PathOf(project, item)}/versions", ct);

    public Task<ApiResult<VersionContent>> GetVersionAsync(string project, Guid item, int version, CancellationToken ct) =>
        api.GetAsync<VersionContent>($"{PathOf(project, item)}/versions/{version}", ct);

    public Task<ApiResult<IReadOnlyList<StatusChange>>> ListStatusChangesAsync(string project, Guid item, CancellationToken ct) =>
        api.ListAsync<StatusChange>($"{PathOf(project, item)}/status-changes", ct);

    private static string PathOf(string project, Guid item) => $"{ProjectApi.PathOf(project)}/items/{item}";
}
