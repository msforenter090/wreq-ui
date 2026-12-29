using System.Text;
using Wreq.Web.Api;

namespace Wreq.Web;

/// <summary>Everything the pages show of one project, with the lookups they need.</summary>
public sealed class ProjectData
{
    private readonly Dictionary<Guid, Item> _items;
    private readonly ILookup<Guid, Link> _from;
    private readonly ILookup<Guid, Link> _to;
    private readonly Dictionary<string, int> _columns;

    public ProjectData(string key, ProjectWorkflow workflow, IReadOnlyList<Item> items, IReadOnlyList<Link> links)
    {
        ArgumentNullException.ThrowIfNull(workflow);

        Key = key;
        Workflow = workflow;
        Items = items;
        _items = items.ToDictionary(i => i.Id);

        // Items and links are read one after the other: leave out a link whose item was created in between.
        Links = [.. links.Where(l => _items.ContainsKey(l.From.Id) && _items.ContainsKey(l.To.Id))];
        _from = Links.ToLookup(l => l.From.Id);
        _to = Links.ToLookup(l => l.To.Id);
        _columns = workflow.Definition.ItemTypes.ToDictionary(t => t.Name, t => Depth(t.Name, []));
    }

    public string Key { get; }

    public ProjectWorkflow Workflow { get; }

    public IReadOnlyList<Item> Items { get; }

    public IReadOnlyList<Link> Links { get; }

    public static async Task<ProjectData> LoadAsync(IWreqApi api, string key, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(api);

        var workflow = await api.GetWorkflowAsync(key, ct);
        var items = await api.GetItemsAsync(key, ct);
        return new ProjectData(key, workflow, items, await api.GetLinksAsync(key, ct));
    }

    public Item? Find(Guid? id) => id is { } value ? _items.GetValueOrDefault(value) : null;

    public ItemType? TypeOf(Item item) => Workflow.Definition.ItemTypes.FirstOrDefault(t => t.Name == item.Type);

    /// <summary>The Markdown fields of an item that have a text, in the order the workflow declares them.</summary>
    public IEnumerable<ItemField> MarkdownOf(Item item) =>
        (TypeOf(item)?.Fields ?? []).Where(f => f.Type == "markdown" && item.Text(f.Name) is not null);

    public IEnumerable<Link> LinksFrom(Item item) => _from[item.Id];

    public IEnumerable<Link> LinksTo(Item item) => _to[item.Id];

    /// <summary>
    /// How far an item type is from the start of the chain: 0 for types that link to no other type (requirement), 1 for
    /// types that link to those (acceptance criterion), and so on. Links within one type do not count.
    /// </summary>
    public int Column(string type) => _columns.GetValueOrDefault(type);

    /// <summary>The items further down the chain that link to this one, e.g. the acceptance criteria of a requirement.</summary>
    public IEnumerable<Item> Children(Item item) =>
        LinksTo(item).Select(l => _items[l.From.Id]).Where(i => Column(i.Type) > Column(item.Type)).Distinct();

    /// <summary>The items one or more steps up the chain that this one links to.</summary>
    public IEnumerable<Item> Parents(Item item) =>
        LinksFrom(item).Select(l => _items[l.To.Id]).Where(i => Column(i.Type) < Column(item.Type)).Distinct();

    /// <summary>The links to items in the same column, e.g. to the requirement this one derives from.</summary>
    public IEnumerable<Link> SidewaysFrom(Item item) => LinksFrom(item).Where(IsSideways);

    /// <summary>True when both ends are in the same column, which is so for every link within one item type.</summary>
    public bool IsSideways(Link link)
    {
        ArgumentNullException.ThrowIfNull(link);
        return Column(link.From.Type) == Column(link.To.Type);
    }

    /// <summary>
    /// The link type that orders the items of a type into a tree, e.g. <c>derivesFrom</c> for requirements: the first one the
    /// workflow declares from the type to itself. Null when there is none.
    /// </summary>
    public LinkType? NestingLink(string type) => Workflow.Definition.LinkTypes.FirstOrDefault(l => l.From == type && l.To == type);

    /// <summary>The links of an item that place it in the tree of its type, e.g. to the requirements it derives from.</summary>
    public IEnumerable<Link> NestingLinks(Item item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return NestingLink(item.Type) is { } type ? LinksFrom(item).Where(l => l.Type == type.Name) : [];
    }

    /// <summary>
    /// The item types that should link to this item when none does, e.g. a requirement without an acceptance criterion.
    /// Only for the start of the chain; empty when something links to the item.
    /// </summary>
    public IReadOnlyList<string> MissingTypes(Item item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return Column(item.Type) > 0 || Children(item).Any()
            ? []
            : [.. Workflow.Definition.LinkTypes.Where(l => l.To == item.Type && l.From != item.Type).Select(l => l.From).Distinct()];
    }

    /// <summary>True when the words appear in the item's title or another of its text fields.</summary>
    public static bool Matches(Item item, string? search)
    {
        ArgumentNullException.ThrowIfNull(item);
        return string.IsNullOrWhiteSpace(search) ||
            item.Fields.Keys.Any(f => item.Text(f)!.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    /// <summary><c>acceptanceCriterion</c> as <c>Acceptance criterion</c>.</summary>
    public static string Words(string identifier)
    {
        ArgumentNullException.ThrowIfNull(identifier);

        var words = new StringBuilder();
        foreach (var c in identifier)
        {
            if (words.Length == 0)
            {
                words.Append(char.ToUpperInvariant(c));
            }
            else if (char.IsUpper(c))
            {
                words.Append(' ').Append(char.ToLowerInvariant(c));
            }
            else
            {
                words.Append(c);
            }
        }

        return words.ToString();
    }

    // Optional links may form a circle, so types already on the way are skipped.
    private int Depth(string type, HashSet<string> seen)
    {
        if (!seen.Add(type))
        {
            return 0;
        }

        var depth = Workflow.Definition.LinkTypes
            .Where(l => l.From == type && l.To != type && !seen.Contains(l.To))
            .Select(l => 1 + Depth(l.To, seen))
            .DefaultIfEmpty(0)
            .Max();
        seen.Remove(type);
        return depth;
    }
}
