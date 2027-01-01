using Wreq.Web.Api;

namespace Wreq.Web.Projects;

/// <summary>Everything in a project, as it was when it was read. It is never corrected, but read again (ADR-6).</summary>
public sealed class ProjectContent
{
    private readonly Dictionary<Guid, Item> _items;
    private readonly ILookup<Guid, Link> _linksFrom;
    private readonly ILookup<Guid, Link> _linksTo;
    private readonly Dictionary<string, string> _missing;

    public Project Project { get; }

    public Workflow Workflow { get; }

    /// <summary>In the order of the item types in the workflow, and of the numbers.</summary>
    public IReadOnlyList<Item> Items { get; }

    public IReadOnlyList<Link> Links { get; }

    /// <summary>Those that have to be reviewed. They are in the order of the items that have changed, and then of those that link to them.</summary>
    public IReadOnlyList<Link> SuspectLinks { get; }

    public ProjectContent(Project project, Workflow workflow, IReadOnlyList<Item> items, IReadOnlyList<Link> links)
    {
        var order = workflow.ItemTypes.Index().ToDictionary(type => type.Item.Name, type => type.Index);
        Project = project;
        Workflow = workflow;
        Items = [.. items.OrderBy(item => order[item.Type])];
        _items = items.ToDictionary(item => item.Id);

        // The links are read after the items. So one of them can belong to an item that was not there yet.
        Links = [.. links.Where(link => _items.ContainsKey(link.From.Id) && _items.ContainsKey(link.To.Id))];
        var place = Items.Index().ToDictionary(item => item.Item.Id, item => item.Index);
        SuspectLinks = [.. Links.Where(link => link.Suspect).OrderBy(link => place[link.To.Id]).ThenBy(link => place[link.From.Id])];
        _linksFrom = Links.ToLookup(link => link.From.Id);
        _linksTo = Links.ToLookup(link => link.To.Id);
        _missing = (
            from type in Columns.Of(workflow)
            where type.Value == 0
            let others = workflow.LinkTypes.Where(link => link.To == type.Key && link.From != type.Key).Select(link => link.From).ToHashSet()
            where others.Count > 0
            select (Type: type.Key, Others: workflow.ItemTypes.Where(other => others.Contains(other.Name)).Select(other => Words.Within(other.Name))))
            .ToDictionary(type => type.Type, type => $"No {OneOf([.. type.Others])}");
    }

    /// <summary>An item that is known to be here, because a link or another part of the project has named it.</summary>
    public Item this[Guid id] => _items[id];

    public Item? Find(Guid id) => _items.GetValueOrDefault(id);

    public ItemType TypeOf(Item item) => Workflow.ItemTypes.First(type => type.Name == item.Type);

    /// <summary>The item no longer counts, as the workflow says it, so it can be removed (REQ-47).</summary>
    public bool IsObsolete(Item item) => TypeOf(item).ObsoleteStatuses.Contains(item.Status);

    public IEnumerable<Link> LinksFrom(Item item) => _linksFrom[item.Id];

    public IEnumerable<Link> LinksTo(Item item) => _linksTo[item.Id];

    /// <summary>The links of an item, in both directions, that have to be reviewed.</summary>
    public int CountSuspectLinks(Item item) =>
        LinksFrom(item).Concat(LinksTo(item)).Where(link => link.Suspect).DistinctBy(link => link.Id).Count();

    /// <summary>The links that the next version of an item puts in doubt. Those that are suspect already do not count.</summary>
    public int CountLinksToFlag(Item item) => LinksTo(item).Count(
        link => !link.Suspect && Workflow.LinkTypes.First(type => type.Name == link.Type).SuspectOnChange);

    /// <summary>
    /// What still has to link to an item, such as "No acceptance criterion or screen" (REQ-10). Null when something does. Only
    /// the types at the start of a chain are checked. That their own items link to each other does not count.
    /// </summary>
    public string? MissingAt(Item item) =>
        LinksTo(item).Any(link => this[link.From.Id].Type != item.Type) ? null : _missing.GetValueOrDefault(item.Type);

    /// <summary>The fields with formatted texts that have a value.</summary>
    public IEnumerable<(Field Field, string Text)> TextsOf(Item item) =>
        from field in TypeOf(item).Fields
        where field.IsMarkdown
        let text = item.TextOf(field.Name)
        where text is not null
        select (field, text);

    private static string OneOf(IReadOnlyList<string> words) =>
        words.Count == 1 ? words[0] : $"{string.Join(", ", words.SkipLast(1))} or {words[^1]}";
}
