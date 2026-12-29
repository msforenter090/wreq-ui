using System.Text.Json;
using Wreq.Web.Api;

namespace Wreq.Web.Tests;

/// <summary>A small project on a workflow like <c>examples/workflow.yaml</c>: test → criterion → requirement, and a document type.</summary>
internal static class TestData
{
    public static readonly ProjectWorkflow Workflow = new("default", 1, new WorkflowDefinition(
        [
            new ItemType("requirement", "REQ", "item", [new("title", "string"), new("kind", "enum"), new("text", "markdown")]),
            new ItemType("acceptanceCriterion", "AC", "item", [new("title", "string"), new("then", "markdown")]),
            new ItemType("behavioralTest", "BT", "item", [new("title", "string")]),
            new ItemType("testPlan", "TP", "document", [new("title", "string"), new("content", "markdown")]),
        ],
        [
            new LinkType("verifies", "acceptanceCriterion", "requirement", true),
            new LinkType("tests", "behavioralTest", "acceptanceCriterion", true),
            new LinkType("derivesFrom", "requirement", "requirement", false),
        ]));

    public static Item Item(string type, string title, string path = "~/a", params (string Name, object Value)[] fields) => new(
        Guid.NewGuid(), type, path, 1, "draft",
        fields.Append(("title", title)).ToDictionary(f => f.Item1, f => JsonSerializer.SerializeToElement(f.Item2)),
        new DateTime(2026, 12, 29, 10, 30, 0, DateTimeKind.Utc));

    public static Link Link(string type, Item from, Item to, bool suspect = false) => new(
        Guid.NewGuid(), type, new LinkEnd(from.Id, from.Type, from.Version), new LinkEnd(to.Id, to.Type, suspect ? 2 : 1), suspect, 1);

    public static ProjectData Data(Item[] items, params Link[] links) => new("WREQ", Workflow, items, links);
}
