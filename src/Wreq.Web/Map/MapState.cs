using Wreq.Web.Api;

namespace Wreq.Web.Map;

/// <summary>What the user has opened on the map.</summary>
public sealed class MapState
{
    public HashSet<string> OpenPaths { get; } = new(StringComparer.Ordinal);

    public HashSet<Guid> OpenItems { get; } = [];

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

    /// <summary>Opens the item, and the path and items above it, so it can be seen with what links to it.</summary>
    public void Reveal(ProjectData data, Item item)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(item);

        // A parent is always in an earlier column, so this ends.
        var top = item;
        OpenItems.Add(item.Id);
        while (data.Parents(top).FirstOrDefault() is { } parent)
        {
            OpenItems.Add(parent.Id);
            top = parent;
        }

        OpenPaths.Add(top.Path);
    }

    /// <summary>Opens every path, and every item that comes before this type, so all items of the type can be seen.</summary>
    public void OpenUpTo(ProjectData data, string type)
    {
        ArgumentNullException.ThrowIfNull(data);

        OpenPaths.UnionWith(data.Items.Select(i => i.Path));
        OpenItems.UnionWith(data.Items.Where(i => data.Column(i.Type) < data.Column(type)).Select(i => i.Id));
    }

    public void Clear()
    {
        OpenPaths.Clear();
        OpenItems.Clear();
    }
}
