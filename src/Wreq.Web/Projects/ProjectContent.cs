using Wreq.Web.Api;

namespace Wreq.Web.Projects;

/// <summary>Everything in a project, as it was when it was read. It is never corrected, but read again (ADR-6).</summary>
public sealed class ProjectContent
{
    private readonly Dictionary<Guid, Item> _items;
    private readonly ILookup<Guid, Link> _linksFrom;
    private readonly ILookup<Guid, Link> _linksTo;

    public Project Project { get; }

    public Workflow Workflow { get; }

    /// <summary>In the order of the item types in the workflow, and of the numbers.</summary>
    public IReadOnlyList<Item> Items { get; }

    public IReadOnlyList<Link> Links { get; }

    public ProjectContent(Project project, Workflow workflow, IReadOnlyList<Item> items, IReadOnlyList<Link> links)
    {
        var order = workflow.ItemTypes.Index().ToDictionary(type => type.Item.Name, type => type.Index);
        Project = project;
        Workflow = workflow;
        Items = [.. items.OrderBy(item => order[item.Type])];
        _items = items.ToDictionary(item => item.Id);

        // The links are read after the items. So one of them can belong to an item that was not there yet.
        Links = [.. links.Where(link => _items.ContainsKey(link.From.Id) && _items.ContainsKey(link.To.Id))];
        _linksFrom = Links.ToLookup(link => link.From.Id);
        _linksTo = Links.ToLookup(link => link.To.Id);
    }

    /// <summary>An item that is known to be here, because a link or another part of the project has named it.</summary>
    public Item this[Guid id] => _items[id];

    public Item? Find(Guid id) => _items.GetValueOrDefault(id);

    public ItemType TypeOf(Item item) => Workflow.ItemTypes.First(type => type.Name == item.Type);

    public IEnumerable<Link> LinksFrom(Item item) => _linksFrom[item.Id];

    public IEnumerable<Link> LinksTo(Item item) => _linksTo[item.Id];
}
