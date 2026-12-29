using Wreq.Web.Api;

namespace Wreq.Web.Map;

public sealed record TypeBox(ItemType Type, int Count, int X, int Y);

/// <param name="Path">The SVG path data.</param>
public sealed record TypeArrow(LinkType Link, string Path, int LabelX, int LabelY);

/// <param name="Suspects">How many suspect links its items have; 0 while it is open, because the items then show them.</param>
public sealed record PathBox(string Path, int Count, int Suspects, bool Open, int Y);

/// <param name="Children">How many items further down the chain link to it.</param>
/// <param name="Under">The item it is indented under, because it derives from that one.</param>
/// <param name="Suspect">One of its own links is suspect.</param>
/// <param name="SuspectBelow">It is closed, and items further down the chain have suspect links.</param>
/// <param name="Branch">The items indented under it. Null when there are none, and during a search, which opens all branches.</param>
public sealed record ItemBox(
    Item Item, Item? Under, int Children, bool Open, bool Suspect, bool SuspectBelow, Branch? Branch, int X, int Y, int Width);

/// <param name="Count">How many items it has, at any depth.</param>
/// <param name="Suspects">How many suspect links those have, with everything further down the chain.</param>
public sealed record Branch(bool Open, int Count, int Suspects);

/// <summary>Stands above an item and names one it derives from, when the item is not indented under that one.</summary>
public sealed record SourceLabel(Link Link, Item Source, int X, int Y, int Width);

public sealed record LinkLine(string Path, bool Suspect, bool Highlighted);

/// <summary>
/// Places a project on the map: the workflow's item types on top, and below them the items in the column of their type,
/// grouped by path. An opened item has the items that link to it on its right. Links between items in the same column
/// (a requirement that derives from another) have no arrows, because those would cross each other: the item is
/// indented under its source, which can hide it again, or names it in a label. Positions are in pixels.
/// </summary>
public sealed class MapLayout
{
    public const int Left = 110;
    public const int BoxWidth = 290;
    public const int ColumnStep = 410;
    public const int TypeHeight = 72;
    public const int PathHeight = 44;
    public const int ItemHeight = 56;
    public const int LabelHeight = 24;
    public const int ToggleWidth = 32;
    private const int Indent = 24;
    private const int MaxIndents = 5;
    private const int Top = 24;
    private const int ChildGap = 6;
    private const int ItemGap = 14;

    private readonly ProjectData _data;
    private readonly MapState _state;
    private readonly string? _search;
    private readonly Dictionary<Guid, bool> _visible = [];
    private readonly Dictionary<Guid, Place> _placed = [];
    private readonly Dictionary<Guid, Place> _hidden = [];
    private readonly List<ItemBox> _items = [];

    private MapLayout(ProjectData data, MapState state, Guid? selected, string? search)
    {
        _data = data;
        _state = state;
        _search = string.IsNullOrWhiteSpace(search) ? null : search;

        var y = PlaceTypes();
        ItemsTop = y;
        y = PlacePaths(y);
        PlaceLines(selected);

        var columns = Types.Select(t => data.Column(t.Type.Name)).Concat(_items.Select(i => data.Column(i.Item.Type))).DefaultIfEmpty(0).Max();
        Width = X(columns) + BoxWidth + 40;
        Height = y + 24;
    }

    /// <summary>The item types that take part in links; <see cref="OtherTypes"/> has the rest.</summary>
    public List<TypeBox> Types { get; } = [];

    public List<TypeArrow> Arrows { get; } = [];

    public List<(ItemType Type, int Count)> OtherTypes { get; } = [];

    public List<PathBox> Paths { get; } = [];

    public IReadOnlyList<ItemBox> Items => _items;

    public List<SourceLabel> Labels { get; } = [];

    public List<LinkLine> Lines { get; } = [];

    /// <summary>The SVG path data of the lines from an item to the ones indented under it.</summary>
    public List<string> TreeLines { get; } = [];

    /// <summary>Where the items start, below the item types.</summary>
    public int ItemsTop { get; }

    public int Width { get; }

    public int Height { get; }

    public static MapLayout Create(ProjectData data, MapState state, Guid? selected = null, string? search = null)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(state);
        return new MapLayout(data, state, selected, search);
    }

    private static int X(int column) => Left + (column * ColumnStep);

    private int PlaceTypes()
    {
        var workflow = _data.Workflow.Definition;
        var counts = _data.Items.CountBy(i => i.Type).ToDictionary();
        var nextY = new Dictionary<int, int>();
        foreach (var type in workflow.ItemTypes)
        {
            var count = counts.GetValueOrDefault(type.Name);
            if (!workflow.LinkTypes.Any(l => l.From == type.Name || l.To == type.Name))
            {
                OtherTypes.Add((type, count));
                continue;
            }

            var column = _data.Column(type.Name);
            var y = nextY.GetValueOrDefault(column, Top);
            Types.Add(new TypeBox(type, count, X(column), y));
            nextY[column] = y + TypeHeight + 44;
        }

        var used = new Dictionary<(string, string), int>();
        foreach (var link in workflow.LinkTypes)
        {
            var from = Types.First(t => t.Type.Name == link.From);
            var to = Types.First(t => t.Type.Name == link.To);
            var nth = used[(link.From, link.To)] = used.GetValueOrDefault((link.From, link.To)) + 1;
            var shift = (nth - 1) * 18;
            if (from == to)
            {
                var bend = from.X - 56 - shift;
                Arrows.Add(new TypeArrow(link, $"M{from.X} {from.Y + 56}C{bend} {from.Y + 56} {bend} {from.Y + 20} {from.X - 4} {from.Y + 20}",
                    from.X - 6, from.Y + TypeHeight + 14 + shift));
            }
            else
            {
                var (y1, y2) = (from.Y + (TypeHeight / 2) + shift, to.Y + (TypeHeight / 2) + shift);
                Arrows.Add(new TypeArrow(link, Line(new Place(from.X, from.X, y1), new Place(to.X, to.X, y2)), from.X - 8, y1 - 8));
            }
        }

        var bottom = Types.Select(t => t.Y + TypeHeight).DefaultIfEmpty(Top - 20).Max();
        return bottom + (OtherTypes.Count > 0 ? 64 : 40);
    }

    private int PlacePaths(int y)
    {
        // An item stands under its path when nothing above it on the map shows it: it starts a chain, or links to nothing.
        var tops = _data.Items.Where(i => !_data.Parents(i).Any() && Visible(i));
        foreach (var group in tops.GroupBy(i => i.Path).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var open = _search is not null || _state.OpenPaths.Contains(group.Key);
            Paths.Add(new PathBox(group.Key, group.Count(), open ? 0 : group.SelectMany(SuspectLinks).Distinct().Count(), open, y));
            if (!open)
            {
                Hide(group, new Place(Left, Left, y + (PathHeight / 2)));
                y += PathHeight + 10;
                continue;
            }

            y += PathHeight + 10;

            y += PlaceGroup([.. group.OrderBy(i => _data.Column(i.Type))], y, ItemGap) + ItemGap + 8;
        }

        return y;
    }

    /// <summary>Places items below each other, each followed by the ones in the group that derive from it, indented.</summary>
    /// <returns>The height they take.</returns>
    private int PlaceGroup(List<Item> group, int y, int gap)
    {
        var start = y;
        var members = group.Select(i => i.Id).ToHashSet();
        var sources = group.ToDictionary(i => i.Id, i => _data.NestingLinks(i).Select(l => l.To.Id).FirstOrDefault(members.Contains));
        var derived = group.ToLookup(i => sources[i.Id]);
        var seen = new HashSet<Guid>();

        // First the items without a source in the group. Any left after that derive from each other in a circle.
        foreach (var item in group.Where(i => sources[i.Id] == Guid.Empty).Concat(group))
        {
            PlaceTree(item, null, 0);
        }

        return y - gap - start;

        // False when the item was placed before, or is hidden.
        bool PlaceTree(Item item, Item? under, int depth)
        {
            if (_placed.ContainsKey(item.Id) || !seen.Add(item.Id))
            {
                return false;
            }

            var below = Below(item);
            var branch = below.Count == 0 || _search is not null
                ? null
                : new Branch(!_state.ClosedBranches.Contains(item.Id), below.Count, below.SelectMany(SuspectLinks).Distinct().Count());
            y += PlaceItem(item, under, branch, depth, y) + gap;
            if (branch is { Open: false })
            {
                seen.UnionWith(below.Select(i => i.Id));
                Hide(below, _placed[item.Id]);
                return true;
            }

            var ends = new List<Place>();
            foreach (var next in derived[item.Id])
            {
                if (PlaceTree(next, item, depth + 1))
                {
                    ends.Add(_placed[next.Id]);
                }
            }

            AddTreeLine(_placed[item.Id], ends);
            return true;
        }

        // Everything that derives from the item within the group, directly or not.
        List<Item> Below(Item item)
        {
            var found = new List<Item>();
            var known = new HashSet<Guid>(seen);
            var next = new Stack<Item>([item]);
            while (next.TryPop(out var current))
            {
                foreach (var child in derived[current.Id].Where(c => !_placed.ContainsKey(c.Id) && known.Add(c.Id)))
                {
                    found.Add(child);
                    next.Push(child);
                }
            }

            return found;
        }
    }

    // Down from the item, with a branch to the left side of each item indented under it.
    private void AddTreeLine(Place item, List<Place> ends)
    {
        if (ends.Count > 0)
        {
            var x = ends[0].Left - (Indent / 2);
            TreeLines.Add($"M{x} {item.Middle + (ItemHeight / 2)}V{ends[^1].Middle}" + string.Concat(ends.Select(e => $"M{x} {e.Middle}H{e.Left}")));
        }
    }

    // Links of items that are not on the map end at the box that hides them.
    private void Hide(IEnumerable<Item> items, Place at)
    {
        foreach (var item in items)
        {
            _hidden[item.Id] = at;
        }
    }

    /// <returns>The height the item takes, with its labels and everything opened on its right.</returns>
    private int PlaceItem(Item item, Item? under, Branch? branch, int depth, int y)
    {
        // Indented boxes are narrower, so the right sides stay in line and the links from the next column end at one place.
        var column = X(_data.Column(item.Type));
        var indent = Indent * Math.Min(depth, MaxIndents);
        var (x, width) = (column + indent, BoxWidth - indent);

        var top = y;
        var nesting = under is null ? null : _data.NestingLinks(item).First(l => l.To.Id == under.Id);
        foreach (var link in _data.SidewaysFrom(item).Where(l => l != nesting))
        {
            Labels.Add(new SourceLabel(link, _data.Find(link.To.Id)!, x, y, width));
            y += LabelHeight;
        }

        _placed[item.Id] = new Place(column, x, y + (ItemHeight / 2));

        var all = _data.Children(item).ToList();
        var shown = _search is null || ProjectData.Matches(item, _search) ? all : [.. all.Where(Visible)];
        var open = shown.Count > 0 && (_state.OpenItems.Contains(item.Id) || (_search is not null && shown.Exists(HasMatch)));
        _items.Add(new ItemBox(
            item, under, all.Count, open, _data.LinksFrom(item).Any(l => l.Suspect), !open && all.SelectMany(SuspectLinks).Any(), branch, x, y, width));

        // A child of two items is on the map once, next to the first.
        var children = open ? shown.Where(c => !_placed.ContainsKey(c.Id)).ToList() : [];
        return y - top + Math.Max(ItemHeight, children.Count == 0 ? 0 : PlaceGroup(children, y, ChildGap));
    }

    private void PlaceLines(Guid? selected)
    {
        var drawn = new HashSet<(Place, Place)>();
        foreach (var link in _data.Links.Where(l => !_data.IsSideways(l)).OrderByDescending(l => l.From.Id == selected || l.To.Id == selected))
        {
            var highlighted = link.From.Id == selected || link.To.Id == selected;

            // An end that is not on the map has no line: a closed item says how many items link to it instead.
            if (End(link.From.Id) is { } from && End(link.To.Id) is { } to && from != to && drawn.Add((from, to)))
            {
                Lines.Add(new LinkLine(Line(from, to), link.Suspect, highlighted));
            }
        }

        Lines.Reverse(); // highlighted ones last, so they are drawn on top
    }

    private Place? End(Guid id) => _placed.GetValueOrDefault(id) ?? _hidden.GetValueOrDefault(id);

    // From the left side of one box to the right side of a box in an earlier column, the other way around for a later column,
    // and around the left side for two boxes in the same column.
    private static string Line(Place from, Place to)
    {
        var (y1, y2) = (from.Middle, to.Middle);
        if (from.Column == to.Column)
        {
            var bend = Math.Min(from.Left, to.Left) - Math.Min(80, 30 + (Math.Abs(y1 - y2) / 10));
            return $"M{from.Left} {y1}C{bend} {y1} {bend} {y2} {to.Left - 4} {y2}";
        }

        var (start, end, pull) = from.Column > to.Column
            ? (from.Left, to.Column + BoxWidth + 4, 60)
            : (from.Column + BoxWidth, to.Left - 4, -60);
        return $"M{start} {y1}C{start - pull} {y1} {end + pull} {y2} {end} {y2}";
    }

    // The suspect links of an item and of everything further down the chain from it.
    private IEnumerable<Link> SuspectLinks(Item item) =>
        _data.LinksFrom(item).Where(l => l.Suspect).Concat(_data.Children(item).SelectMany(SuspectLinks));

    private bool HasMatch(Item item) => ProjectData.Matches(item, _search) || _data.Children(item).Any(HasMatch);

    private bool Visible(Item item)
    {
        if (!_visible.TryGetValue(item.Id, out var visible))
        {
            visible = _search is null || HasMatch(item);
            _visible[item.Id] = visible;
        }

        return visible;
    }

    /// <param name="Column">The left side of its column.</param>
    /// <param name="Left">Its own left side, further right when it is indented.</param>
    private sealed record Place(int Column, int Left, int Middle);
}
