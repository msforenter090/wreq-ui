using Wreq.Web.Api;

namespace Wreq.Web.Map;

/// <summary>What the user has opened on the map. Paths and items start closed; the branches of a tree start open.</summary>
public sealed class MapState
{
    public HashSet<string> OpenPaths { get; } = new(StringComparer.Ordinal);

    public HashSet<Guid> OpenItems { get; } = [];

    /// <summary>The items whose derived items are hidden.</summary>
    public HashSet<Guid> ClosedBranches { get; } = [];

    public void Toggle(string path)
    {
        if (!OpenPaths.Remove(path))
        {
            OpenPaths.Add(path);
        }
    }

    public void Toggle(Guid item)
    {
        if (!OpenItems.Remove(item))
        {
            OpenItems.Add(item);
        }
    }

    public void ToggleBranch(Guid item)
    {
        if (!ClosedBranches.Remove(item))
        {
            ClosedBranches.Add(item);
        }
    }

    /// <summary>Opens the item, and the path, branches and items above it, so it can be seen with what links to it.</summary>
    public void Reveal(ProjectData data, Item item)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(item);

        // A parent is always in an earlier column, so this ends.
        var top = item;
        OpenItems.Add(item.Id);
        OpenBranchesAbove(data, item);
        while (data.Parents(top).FirstOrDefault() is { } parent)
        {
            OpenItems.Add(parent.Id);
            OpenBranchesAbove(data, parent);
            top = parent;
        }

        OpenPaths.Add(top.Path);
    }

    /// <summary>Opens every path and branch, and every item that comes before this type, so all items of the type can be seen.</summary>
    public void OpenUpTo(ProjectData data, string type)
    {
        ArgumentNullException.ThrowIfNull(data);

        ClosedBranches.Clear();
        OpenPaths.UnionWith(data.Items.Select(i => i.Path));
        OpenItems.UnionWith(data.Items.Where(i => data.Column(i.Type) < data.Column(type)).Select(i => i.Id));
    }

    public void Clear()
    {
        OpenPaths.Clear();
        OpenItems.Clear();
        ClosedBranches.Clear();
    }

    private void OpenBranchesAbove(ProjectData data, Item item)
    {
        // Items may derive from each other in a circle, so each one is followed once.
        var seen = new HashSet<Guid> { item.Id };
        var next = new Stack<Item>([item]);
        while (next.TryPop(out var current))
        {
            foreach (var source in data.NestingLinks(current).Select(l => data.Find(l.To.Id)!).Where(s => seen.Add(s.Id)))
            {
                ClosedBranches.Remove(source.Id);
                next.Push(source);
            }
        }
    }
}
