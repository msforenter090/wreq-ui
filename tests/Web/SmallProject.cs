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
        [new("requirement", "REQ"), new("acceptanceCriterion", "AC"), new("screen", "SCR"), new("behavioralTest", "BT"), new("decision", "ADR")],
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

    public SmallProject With(string path, params string[] numbers)
    {
        foreach (var number in numbers)
        {
            var type = _workflow.ItemTypes.Single(type => type.Prefix == number.Split('-')[0]).Name;
            var fields = new Dictionary<string, JsonElement> { ["title"] = JsonSerializer.SerializeToElement($"Title of {number}") };
            _items.Add(new Item(IdOf(number), number, type, path, "draft", fields));
        }

        return this;
    }

    public SmallProject Link(string type, string from, string to, bool suspect = false)
    {
        _links.Add(new Link(Guid.NewGuid(), type, new LinkEnd(IdOf(from)), new LinkEnd(IdOf(to)), suspect));
        return this;
    }

    public ProjectContent Read() => new(new Project("SHOP", "Web shop", new WorkflowRef("wreq", 1)), _workflow, _items, _links);

    public ProjectMap Map() => new(Read());

    /// <summary>Always the same one for a number.</summary>
    public static Guid IdOf(string number) => new([.. System.Text.Encoding.ASCII.GetBytes(number.PadRight(16))]);
}
