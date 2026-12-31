using Wreq.Web.Api;
using Wreq.Web.Projects;

namespace Wreq.Web.Map;

/// <summary>An item beside the one it links to.</summary>
/// <param name="Links">Usually one. Two items can also be linked in several ways.</param>
public sealed record LinkedItem(Item Item, IReadOnlyList<Link> Links);

/// <summary>
/// Where each item has its place on the map, whether it can be seen or not: in the row of a path, indented under another
/// one, or beside the items it links to. What is open is in <see cref="MapState"/>.
/// </summary>
public sealed class ProjectMap
{
    private readonly Dictionary<string, int> _columns;
    private readonly Dictionary<Guid, Link> _treeLinks = [];
    private readonly ILookup<Guid, LinkedItem> _beside;
    private readonly ILookup<Guid, Item> _derived;
    private readonly ILookup<Guid, Link> _named;
    private readonly ILookup<string, Item> _paths;

    // Null when nothing is hidden.
    private readonly HashSet<Guid>? _shown;

    public ProjectContent Content { get; }

    /// <summary>The items that have a place on this map.</summary>
    public IEnumerable<Item> Items => Content.Items.Where(IsShown);

    /// <summary>The paths that have a row, each one before those below it.</summary>
    public IReadOnlyList<string> Paths { get; }

    public ProjectMap(ProjectContent content)
    {
        Content = content;
        _columns = Columns.Of(content.Workflow);
        _beside = (
            from item in content.Items
            from links in LinesFrom(item).GroupBy(link => link.To.Id)
            select (Target: links.Key, Linked: new LinkedItem(item, [.. links]))).ToLookup(place => place.Target, place => place.Linked);

        var named = new List<Link>();
        foreach (var item in content.Items)
        {
            foreach (var link in content.LinksFrom(item).Where(link => !IsLine(link)))
            {
                if (!MakesTree(link) || !_treeLinks.TryAdd(item.Id, link))
                {
                    named.Add(link);
                }
            }
        }

        _named = named.ToLookup(link => link.From.Id);
        _derived = content.Items.Where(item => _treeLinks.ContainsKey(item.Id)).ToLookup(item => _treeLinks[item.Id].To.Id);
        _paths = content.Items.Where(IsInRow).ToLookup(item => item.Path);

        // Without this, "a-b" would be between "a" and "a/c".
        Paths = [.. _paths.Select(path => path.Key).OrderBy(path => path.Replace('/', '\0'), StringComparer.Ordinal)];
    }

    private ProjectMap(ProjectMap whole, HashSet<Guid> shown)
    {
        (Content, _columns, _treeLinks) = (whole.Content, whole._columns, whole._treeLinks);
        (_beside, _derived, _named, _paths, _shown) = (whole._beside, whole._derived, whole._named, whole._paths, shown);
        Paths = [.. whole.Paths.Where(path => _paths[path].Any(IsShown))];
    }

    /// <summary>The same map with nothing but these items, and those that lead to their places (REQ-9).</summary>
    public ProjectMap Only(IEnumerable<Item> items)
    {
        var shown = new HashSet<Guid>();
        foreach (var item in items)
        {
            Add(item);
        }

        return new ProjectMap(this, shown);

        void Add(Item item)
        {
            if (!shown.Add(item.Id))
            {
                return;
            }

            foreach (var way in TreeLinkOf(item) is { } link ? [link] : LinesFrom(item))
            {
                Add(Content[way.To.Id]);
            }
        }
    }

    public int ColumnOf(string type) => _columns[type];

    /// <summary>The items of a path that are not indented under another one.</summary>
    public IEnumerable<Item> ItemsAt(string path) => _paths[path].Where(item => !_treeLinks.ContainsKey(item.Id) && IsShown(item));

    /// <summary>The items that are indented under this one.</summary>
    public IEnumerable<Item> DerivedFrom(Item item) => _derived[item.Id].Where(IsShown);

    /// <summary>The link that says under which item this one is indented.</summary>
    public Link? TreeLinkOf(Item item) => _treeLinks.GetValueOrDefault(item.Id);

    /// <summary>The items on the right of this one.</summary>
    public IEnumerable<LinkedItem> LinkedTo(Item item) => _beside[item.Id].Where(linked => IsShown(linked.Item));

    /// <summary>The links that lead to the items this one is beside of. It is in the row of a path when there are none.</summary>
    public IEnumerable<Link> LinesFrom(Item item) => Content.LinksFrom(item).Where(IsLine);

    /// <summary>The links that no line shows. So a label names their targets.</summary>
    public IEnumerable<Link> NamedAbove(Item item) => _named[item.Id];

    private bool IsShown(Item item) => _shown?.Contains(item.Id) ?? true;

    private bool IsLine(Link link) => ColumnOf(Content[link.To.Id].Type) < ColumnOf(Content[link.From.Id].Type);

    private bool IsInRow(Item item) => !LinesFrom(item).Any();

    private bool MakesTree(Link link)
    {
        var (item, source) = (Content[link.From.Id], Content[link.To.Id]);
        return link.Type == Content.Workflow.LinkTypes.FirstOrDefault(type => type.From == item.Type && type.To == item.Type)?.Name
            && item.Path == source.Path && IsInRow(item) && IsInRow(source) && !IsUnder(source, item);
    }

    /// <summary>Items can also derive from each other in a circle.</summary>
    private bool IsUnder(Item item, Item other)
    {
        for (var at = item; _treeLinks.TryGetValue(at.Id, out var link); at = Content[link.To.Id])
        {
            if (link.To.Id == other.Id)
            {
                return true;
            }
        }

        return false;
    }
}
