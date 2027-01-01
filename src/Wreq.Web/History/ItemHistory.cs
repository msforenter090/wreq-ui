using Wreq.Web.Api;
using Wreq.Web.Projects;

namespace Wreq.Web.History;

/// <param name="Changes">How its status has changed, oldest first.</param>
public sealed record PastVersion(ItemVersion Version, IReadOnlyList<StatusChange> Changes);

/// <summary>The versions of an item, newest first, and what is in those that the user wants to see.</summary>
public sealed record ItemHistory(IReadOnlyList<PastVersion> Versions)
{
    /// <summary>One version in full.</summary>
    public VersionContent? Full { get; init; }

    /// <summary>Two versions compared. Null when there is nothing before the one to compare it with.</summary>
    public Comparison? Comparison { get; init; }

    /// <summary>A version that the address names, and that does not exist.</summary>
    public int? Unknown { get; init; }
}

public interface IHistoryReader
{
    /// <param name="address">Names the versions. Without any, the last change is shown: the newest version and the one before.</param>
    Task<ApiResult<ItemHistory>> ReadAsync(ProjectAddress address, Item item, ItemType type, CancellationToken ct);

    Task<ApiResult<Comparison>> CompareAsync(string project, Item item, ItemType type, int from, int to, CancellationToken ct);
}

public sealed class HistoryReader(IHistoryApi api) : IHistoryReader
{
    public async Task<ApiResult<ItemHistory>> ReadAsync(ProjectAddress address, Item item, ItemType type, CancellationToken ct)
    {
        var reading = (Versions: api.ListVersionsAsync(address.Key, item.Id, ct), Changes: api.ListStatusChangesAsync(address.Key, item.Id, ct));
        var (versions, changes) = (await reading.Versions, await reading.Changes);
        if ((versions.Error ?? changes.Error) is { } error)
        {
            return error;
        }

        var changesOf = changes.Value.ToLookup(change => change.Version);
        var history = new ItemHistory(
            [.. versions.Value.OrderByDescending(version => version.Version).Select(version => new PastVersion(version, [.. changesOf[version.Version]]))]);
        var newer = address.ToVersion ?? history.Versions[0].Version.Version;
        int[] wanted = address.Version is { } one ? [one] : [address.FromVersion ?? newer - 1, newer];
        if (wanted[0] == 0)
        {
            return history;
        }

        if (wanted.Where(number => versions.Value.All(version => version.Version != number)).ToList() is [var unknown, ..])
        {
            return history with { Unknown = unknown };
        }

        return wanted.Length == 1
            ? (await api.GetVersionAsync(address.Key, item.Id, wanted[0], ct)).Select(content => history with { Full = content })
            : (await CompareAsync(address.Key, item, type, wanted[0], wanted[1], ct)).Select(comparison => history with { Comparison = comparison });
    }

    public async Task<ApiResult<Comparison>> CompareAsync(
        string project, Item item, ItemType type, int from, int to, CancellationToken ct)
    {
        var contents = await Task.WhenAll(api.GetVersionAsync(project, item.Id, from, ct), api.GetVersionAsync(project, item.Id, to, ct));
        return contents.FirstOrDefault(content => !content.IsSuccess)?.Error is { } error
            ? error
            : Comparison.Of(type, contents[0].Value, contents[1].Value);
    }
}
