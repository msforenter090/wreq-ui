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
    public static readonly Workflow Usual = new(
        [
            Type("requirement", "REQ", new("kind", "enum"), new("estimate", "integer"), new("text", "markdown"), new("rationale", "markdown")),
            Type("acceptanceCriterion", "AC"),
            Type("screen", "SCR"),
            Type("behavioralTest", "BT"),
            Type("decision", "ADR", new Field("context", "markdown")),
        ],
        [
            new("verifies", "acceptanceCriterion", "requirement", Required: true),
            new("implements", "screen", "requirement", Required: false),
            new("tests", "behavioralTest", "acceptanceCriterion", Required: true),
            new("derivesFrom", "requirement", "requirement", Required: false),
        ]);

    private readonly Workflow _workflow;
    private readonly List<Item> _items = [];
    private readonly List<Link> _links = [];

    public SmallProject(Workflow? workflow = null) => _workflow = workflow ?? Usual;

    public static ItemType Type(string name, string prefix, params Field[] fields) =>
        new(name, prefix, [new Field("title", "string"), .. fields], ["draft", "in-review", "approved"]);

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

    public ProjectContent Read() => new(new Project("SHOP", "Web shop", new WorkflowRef("wreq", 1)), _workflow, _items, _links);

    public ProjectMap Map() => new(Read());

    /// <summary>Always the same one for a number.</summary>
    public static Guid IdOf(string number) => new([.. System.Text.Encoding.ASCII.GetBytes(number.PadRight(16))]);
}
