using Wreq.Web.Api;

namespace Wreq.Web.Map;

/// <summary>What the user has opened on the map. It is not part of the address (REQ-29).</summary>
public sealed class MapState
{
    private readonly HashSet<string> _paths = [];
    private readonly HashSet<Guid> _items = [];

    // The other way round than the rest: a tree is open until somebody closes a branch.
    private readonly HashSet<Guid> _closedBranches = [];

    public bool IsOpen(string path) => _paths.Contains(path);

    public bool IsOpen(Item item) => _items.Contains(item.Id);

    public bool IsBranchOpen(Item item) => !_closedBranches.Contains(item.Id);

    public void Toggle(string path) => Toggle(_paths, path);

    public void ToggleBranch(Item item) => Toggle(_closedBranches, item.Id);

    public void Open(Item item) => _items.Add(item.Id);

    public void Close(Item item) => _items.Remove(item.Id);

    public void CloseAll()
    {
        _paths.Clear();
        _items.Clear();
        _closedBranches.Clear();
    }

    /// <summary>Opens what is above an item. When it is in several places, the first one is enough.</summary>
    public void Show(ProjectMap map, Item item)
    {
        if (map.LinesFrom(item).FirstOrDefault() is { } line)
        {
            ShowBeside(map, line);
            return;
        }

        _paths.Add(item.Path);
        for (var link = map.TreeLinkOf(item); link is not null; link = map.TreeLinkOf(map.Content[link.To.Id]))
        {
            _closedBranches.Remove(link.To.Id);
        }
    }

    /// <summary>Opens what is above all these items, in every place they have.</summary>
    public void ShowAll(ProjectMap map, IEnumerable<Item> items)
    {
        foreach (var item in items)
        {
            Show(map, item);
            foreach (var line in map.LinesFrom(item))
            {
                ShowBeside(map, line);
            }
        }
    }

    private void ShowBeside(ProjectMap map, Link line)
    {
        var target = map.Content[line.To.Id];
        Open(target);
        Show(map, target);
    }

    private static void Toggle<T>(HashSet<T> set, T value)
    {
        if (!set.Remove(value))
        {
            set.Add(value);
        }
    }
}
