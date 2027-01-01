using System.Text.Json;
using Wreq.Web.Api;
using Wreq.Web.Map;
using Wreq.Web.Projects;

namespace Wreq.Web.Tests;

/// <summary>
/// A project for a test. An item is named by its number, such as <c>AC-3</c>, and its type follows from the letters. Its
/// workflow is like that of wreq-ui, unless the test has one of its own.
/// </summary>
public sealed class SmallProject
{
    public static readonly Workflow Usual = WorkflowOf(
        [
            Type(
                "requirement",
                "REQ",
                new("kind", "enum", Required: true, ["functional", "usability"], null, null),
                new("priority", "enum", Required: false, ["must", "should"], null, null),
                new("estimate", "integer", Required: false, [], 0, null),
                Markdown("text"),
                Markdown("rationale")),
            Type("acceptanceCriterion", "AC"),
            Type("screen", "SCR"),
            Type("behavioralTest", "BT"),
            Type("decision", "ADR", Markdown("context")),
        ],
        [
            new("verifies", "acceptanceCriterion", "requirement", SuspectOnChange: true, Required: true),
            new("implements", "screen", "requirement", SuspectOnChange: true, Required: false),
            new("tests", "behavioralTest", "acceptanceCriterion", SuspectOnChange: true, Required: true),
            new("derivesFrom", "requirement", "requirement", SuspectOnChange: true, Required: false),
        ]);

    private readonly Workflow _workflow;
    private readonly List<Item> _items = [];
    private readonly List<Link> _links = [];

    public SmallProject(Workflow? workflow = null) => _workflow = workflow ?? Usual;

    public static Workflow WorkflowOf(IReadOnlyList<ItemType> itemTypes, IReadOnlyList<LinkType> linkTypes) => new(
        [
            new("draft", "in-review"),
            new("draft", "approved"),
            new("draft", "obsolete"),
            new("in-review", "draft"),
            new("in-review", "approved"),
            new("approved", "draft"),
            new("approved", "obsolete"),
        ],
        itemTypes,
        linkTypes);

    public static ItemType Type(string name, string prefix, params Field[] fields) =>
        new(name, "item", prefix, [new("title", "string", Required: true, [], null, null), .. fields]);

    public static Field Markdown(string name) => new(name, "markdown", Required: false, [], null, null);

    public SmallProject With(string path, params string[] numbers)
    {
        foreach (var number in numbers)
        {
            var type = _workflow.ItemTypes.Single(type => type.Prefix == number.Split('-')[0]).Name;
            var fields = new Dictionary<string, JsonElement> { ["title"] = JsonSerializer.SerializeToElement($"Title of {number}") };
            _items.Add(new Item(IdOf(number), number, type, path, 1, 1, "draft", fields, new DateTime(2027, 1, 1, 8, 30, 0, DateTimeKind.Utc)));
        }

        return this;
    }

    /// <summary>Gives a field of an item a value: a text or a whole number.</summary>
    public SmallProject Set(string number, string field, object value)
    {
        Change(number, item => item with
        {
            Fields = new Dictionary<string, JsonElement>(item.Fields) { [field] = JsonSerializer.SerializeToElement(value) },
        });
        return this;
    }

    public SmallProject Change(string number, Func<Item, Item> change)
    {
        var index = _items.FindIndex(item => item.Number == number);
        _items[index] = change(_items[index]);
        return this;
    }

    public SmallProject Link(string type, string from, string to, bool suspect = false)
    {
        _links.Add(new Link(Guid.NewGuid(), type, new LinkEnd(IdOf(from), 1), new LinkEnd(IdOf(to), suspect ? 2 : 1), suspect, 1));
        return this;
    }

    public Link LinkOf(string from, string to) => _links.Single(link => (link.From.Id, link.To.Id) == (IdOf(from), IdOf(to)));

    /// <summary>Puts another link in the place of one, or none.</summary>
    public SmallProject ChangeLink(string from, string to, Func<Link, Link?> change)
    {
        var index = _links.IndexOf(LinkOf(from, to));
        var changed = change(_links[index]);
        _links.RemoveAt(index);
        if (changed is not null)
        {
            _links.Insert(index, changed);
        }

        return this;
    }

    public ProjectContent Read() => new(new Project("SHOP", "Web shop", new WorkflowRef("wreq", 1)), _workflow, _items, _links);

    public ProjectMap Map() => new(Read());

    /// <summary>Always the same one for a number.</summary>
    public static Guid IdOf(string number) => new([.. System.Text.Encoding.ASCII.GetBytes(number.PadRight(16))]);
}
