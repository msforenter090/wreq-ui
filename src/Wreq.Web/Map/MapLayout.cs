using Wreq.Web.Api;

namespace Wreq.Web.Map;

public sealed record TypeBox(ItemType Type, int Count, int X, int Y);

/// <param name="Path">The SVG path data.</param>
public sealed record TypeArrow(LinkType Link, string Path, int LabelX, int LabelY);

public sealed record PathBox(string Path, int Count, int Suspects, bool Open, int Y);

/// <param name="Children">How many items further down the chain link to it.</param>
/// <param name="Suspect">One of its links up the chain is suspect.</param>
/// <param name="SuspectBelow">It is closed, and links to it or below it are suspect.</param>
public sealed record ItemBox(Item Item, int Children, bool Open, bool Suspect, bool SuspectBelow, int X, int Y);

public sealed record LinkLine(string Path, bool Suspect, bool Highlighted);

/// <summary>
/// Places a project on the map: the workflow's item types on top, and below them the items in the column of their type,
/// grouped by path. An opened item has the items that link to it on its right. Positions are in pixels.
/// </summary>
public sealed class MapLayout
{
    public const int Left = 110;
    public const int BoxWidth = 290;
    public const int ColumnStep = 410;
    public const int TypeHeight = 72;
    public const int PathHeight = 44;
    public const int ItemHeight = 56;
    private const int Top = 24;
    private const int ChildGap = 6;
    private const int ItemGap = 14;

    private readonly ProjectData _data;
    private readonly MapState _state;
    private readonly string? _search;
    private readonly Dictionary<Guid, bool> _visible = [];
    private readonly Dictionary<Guid, (int X, int Middle)> _placed = [];
    private readonly Dictionary<string, int> _pathMiddles = new(StringComparer.Ordinal);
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

    public List<LinkLine> Lines { get; } = [];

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
                Arrows.Add(new TypeArrow(link, Line(from.X, y1, to.X, y2), from.X - 8, y1 - 8));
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
            Paths.Add(new PathBox(group.Key, group.Count(), open ? 0 : group.Sum(SuspectsBelow), open, y));
            _pathMiddles[group.Key] = y + (PathHeight / 2);
            y += PathHeight + 10;
            if (!open)
            {
                continue;
            }

            foreach (var item in group.OrderBy(i => _data.Column(i.Type)))
            {
                y += PlaceItem(item, y) + ItemGap;
            }

            y += 8;
        }

        return y;
    }

    /// <returns>The height the item takes with everything opened below it.</returns>
    private int PlaceItem(Item item, int y)
    {
        var x = X(_data.Column(item.Type));
        _placed[item.Id] = (x, y + (ItemHeight / 2));

        var all = _data.Children(item).ToList();
        var shown = _search is null || ProjectData.Matches(item, _search) ? all : [.. all.Where(Visible)];
        var open = shown.Count > 0 && (_state.OpenItems.Contains(item.Id) || (_search is not null && shown.Exists(HasMatch)));
        _items.Add(new ItemBox(
            item, all.Count, open,
            _data.LinksFrom(item).Any(l => l.Suspect && _data.Column(l.To.Type) < _data.Column(item.Type)),
            !open && SuspectsBelow(item) > 0, x, y));
        if (!open)
        {
            return ItemHeight;
        }

        var next = y;
        foreach (var child in shown.Where(c => !_placed.ContainsKey(c.Id)))
        {
            next += PlaceItem(child, next) + ChildGap;
        }

        return Math.Max(ItemHeight, next - ChildGap - y);
    }

    private void PlaceLines(Guid? selected)
    {
        var drawn = new HashSet<(int, int, int, int)>();
        foreach (var link in _data.Links.OrderByDescending(l => l.From.Id == selected || l.To.Id == selected))
        {
            var highlighted = link.From.Id == selected || link.To.Id == selected;
            var from = End(link.From.Id);
            var to = End(link.To.Id);
            // Two ends in the same closed path need no line, and several links between two closed paths need only one.
            if (from is not var (x1, y1) || to is not var (x2, y2) || (x1, y1) == (x2, y2) || !drawn.Add((x1, y1, x2, y2)))
            {
                continue;
            }

            // Links between a closed item and one not on the map are counted on the closed item instead.
            Lines.Add(new LinkLine(Line(x1, y1, x2, y2), link.Suspect, highlighted));
        }

        Lines.Reverse(); // highlighted ones last, so they are drawn on top
    }

    // A start-of-chain item in a closed path is represented by that path.
    private (int X, int Middle)? End(Guid id)
    {
        if (_placed.TryGetValue(id, out var place))
        {
            return place;
        }

        var item = _data.Find(id)!;
        return !_data.Parents(item).Any() && _pathMiddles.TryGetValue(item.Path, out var middle) ? (Left, middle) : null;
    }

    // From the left side of the source to the right side of the target, or around the left when both are in one column.
    private static string Line(int x1, int y1, int x2, int y2)
    {
        if (x1 == x2)
        {
            var bend = x1 - Math.Min(92, 26 + (Math.Abs(y1 - y2) / 10));
            return $"M{x1} {y1}C{bend} {y1} {bend} {y2} {x2 - 4} {y2}";
        }

        var (start, end) = x1 > x2 ? (x1, x2 + BoxWidth + 4) : (x1 + BoxWidth, x2 - 4);
        var pull = x1 > x2 ? 60 : -60;
        return $"M{start} {y1}C{start - pull} {y1} {end + pull} {y2} {end} {y2}";
    }

    private int SuspectsBelow(Item item) => _data.Children(item).Sum(SuspectsBelow) +
        _data.LinksTo(item).Count(l => l.Suspect && _data.Column(l.From.Type) > _data.Column(item.Type));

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
}
