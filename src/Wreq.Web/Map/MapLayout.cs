using Wreq.Web.Api;
using Wreq.Web.Projects;

namespace Wreq.Web.Map;

/// <param name="Hidden">Only when the path is closed.</param>
/// <param name="Items">Only when it is open.</param>
public sealed record PathRow(string Path, bool IsOpen, Hidden? Hidden, IReadOnlyList<TreeRow> Items);

/// <summary>An item in the row of a path, with those that are indented under it.</summary>
/// <param name="Depth">How far it is indented.</param>
public sealed record TreeRow(MapBox Box, int Depth, Branch? Branch);

/// <param name="Count">How many items are in the branch, however deep.</param>
/// <param name="Suspect">How many suspect links it hides. 0 while it is open.</param>
public sealed record Branch(bool IsOpen, int Count, int Suspect, IReadOnlyList<TreeRow> Items);

/// <summary>One item on the map.</summary>
/// <param name="IsSuspect">The link that leads to its place is suspect.</param>
/// <param name="Hidden">Only when the item is closed, and others link to it.</param>
/// <param name="Linked">The items on its right. Only when it is open.</param>
/// <param name="AlsoLinkedTo">The numbers of the items that it is beside of in another place.</param>
public sealed record MapBox(
    Item Item,
    int Column,
    bool IsSuspect,
    bool IsOpen,
    Hidden? Hidden,
    IReadOnlyList<MapBox> Linked,
    IReadOnlyList<Label> Labels,
    IReadOnlyList<string> AlsoLinkedTo);

/// <summary>Names an item that this one links to, where no line can show it (REQ-5).</summary>
public sealed record Label(Item Target, string Words, bool IsSuspect);

/// <summary>What a closed part says (REQ-6).</summary>
/// <param name="Items">Such as <c>9 REQ, 30 AC</c>.</param>
public sealed record Hidden(string Items, int Suspect);

/// <summary>What there is to draw, from the top of the map to its end. It is made anew after each click.</summary>
public sealed record MapLayout(IReadOnlyList<PathRow> Paths)
{
    // Further to the right, no title could be read any more (REQ-4).
    private const int MostSteps = 5;

    public static MapLayout Of(ProjectMap map, MapState state)
    {
        return new MapLayout([.. map.Paths.Select(PathOf)]);

        PathRow PathOf(string path)
        {
            var items = map.ItemsAt(path);
            if (state.IsOpen(path))
            {
                return new PathRow(path, IsOpen: true, Hidden: null, [.. items.Select(item => RowOf(item, 0))]);
            }

            var hidden = new Sum(map);
            hidden.AddTrees(items);
            return new PathRow(path, IsOpen: false, new Hidden(CountByType(map.Content, hidden.Items), hidden.Suspect), []);
        }

        TreeRow RowOf(Item item, int depth) =>
            new(BoxOf(item, map.TreeLinkOf(item)?.Suspect ?? false, besideOf: null), Math.Min(depth, MostSteps), BranchOf(item, depth));

        Branch? BranchOf(Item item, int depth)
        {
            var derived = map.DerivedFrom(item).ToList();
            if (derived.Count == 0)
            {
                return null;
            }

            var isOpen = state.IsBranchOpen(item);
            var hidden = new Sum(map);
            hidden.AddTrees(derived);
            return new Branch(
                isOpen, CountDerived(item), isOpen ? 0 : hidden.Suspect, isOpen ? [.. derived.Select(one => RowOf(one, depth + 1))] : []);
        }

        int CountDerived(Item item) => map.DerivedFrom(item).Sum(derived => 1 + CountDerived(derived));

        MapBox BoxOf(Item item, bool isSuspect, Item? besideOf)
        {
            var linked = map.LinkedTo(item).ToList();
            var isOpen = linked.Count > 0 && state.IsOpen(item);
            return new MapBox(
                item,
                map.ColumnOf(item.Type),
                isSuspect,
                isOpen,
                isOpen || linked.Count == 0 ? null : HiddenBehind(item, linked),
                isOpen ? [.. linked.Select(one => BoxOf(one.Item, one.Links.Any(link => link.Suspect), item))] : [],
                [.. map.NamedAbove(item).Select(link => new Label(map.Content[link.To.Id], Words.OfLink(link.Type), link.Suspect))],
                besideOf is null ? [] : OthersThan(besideOf, item));
        }

        // The number says how many boxes a click opens. Suspect links are also counted when they are further away.
        Hidden HiddenBehind(Item item, IEnumerable<LinkedItem> linked)
        {
            var hidden = new Sum(map);
            hidden.AddLinkedTo(item);
            return new Hidden(CountByType(map.Content, linked.Select(one => one.Item)), hidden.Suspect);
        }

        List<string> OthersThan(Item target, Item item) =>
            [.. map.LinesFrom(item).Where(line => line.To.Id != target.Id).Select(line => map.Content[line.To.Id].Number).Distinct()];
    }

    /// <summary>Whether an item is drawn, in any place.</summary>
    public bool Shows(Item item)
    {
        return Paths.SelectMany(path => path.Items).Any(IsInRow);

        bool IsInRow(TreeRow row) => IsInBox(row.Box) || (row.Branch?.Items.Any(IsInRow) ?? false);

        bool IsInBox(MapBox box) => box.Item.Id == item.Id || box.Linked.Any(IsInBox);
    }

    private static string CountByType(ProjectContent content, IEnumerable<Item> items) => string.Join(
        ", ",
        from type in content.Workflow.ItemTypes
        join item in items on type.Name equals item.Type into ofType
        where ofType.Any()
        select $"{ofType.Count()} {type.Prefix}");

    /// <summary>Counts each item and each suspect link once, however many places they have.</summary>
    private sealed class Sum(ProjectMap map)
    {
        private readonly Dictionary<Guid, Item> _items = [];
        private readonly HashSet<Guid> _suspect = [];

        public IReadOnlyCollection<Item> Items => _items.Values;

        public int Suspect => _suspect.Count;

        public void AddTrees(IEnumerable<Item> items)
        {
            foreach (var item in items)
            {
                Add(map.TreeLinkOf(item) is { } link ? [link] : []);
                AddItem(item);
                AddTrees(map.DerivedFrom(item));
            }
        }

        public void AddLinkedTo(Item item)
        {
            foreach (var linked in map.LinkedTo(item))
            {
                Add(linked.Links);
                AddItem(linked.Item);
            }
        }

        private void AddItem(Item item)
        {
            if (_items.TryAdd(item.Id, item))
            {
                Add(map.NamedAbove(item));
                AddLinkedTo(item);
            }
        }

        private void Add(IEnumerable<Link> links) => _suspect.UnionWith(links.Where(link => link.Suspect).Select(link => link.Id));
    }
}
