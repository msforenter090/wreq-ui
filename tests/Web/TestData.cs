using System.Text.Json;
using Wreq.Web.Api;

namespace Wreq.Web.Tests;

/// <summary>A small project on a workflow like <c>examples/wreq/workflow.yaml</c> of wreq: test → criterion → requirement, and a document type.</summary>
internal static class TestData
{
    private static readonly string[] Statuses = ["draft", "approved", "obsolete"];

    public static readonly ProjectWorkflow Workflow = new("default", 1, new WorkflowDefinition(
        [
            Type("requirement", "REQ", Field("title", "string", true), Field("kind", "enum", true) with { Values = ["functional", "constraint"] },
                Field("estimate", "integer") with { Min = 0 }, Field("text", "markdown")),
            Type("acceptanceCriterion", "AC", Field("title", "string", true), Field("then", "markdown")),
            Type("behavioralTest", "BT", Field("title", "string", true)),
            Type("testPlan", "TP", Field("title", "string", true), Field("content", "markdown")) with { Kind = "document" },
        ],
        [
            new LinkType("verifies", "acceptanceCriterion", "requirement", true, true),
            new LinkType("tests", "behavioralTest", "acceptanceCriterion", true, true),
            new LinkType("derivesFrom", "requirement", "requirement", false, true),
        ]));

    public static ItemType Type(string name, string prefix, params ItemField[] fields) => new(name, prefix, "item", fields, Statuses, "draft");

    public static ItemField Field(string name, string type, bool required = false) => new(name, type, required, [], null, null);

    public static Item Item(string type, string title, string path = "~/a", params (string Name, object Value)[] fields) => new(
        Guid.NewGuid(), type, path, 1, 1, "draft",
        fields.Append(("title", title)).ToDictionary(f => f.Item1, f => JsonSerializer.SerializeToElement(f.Item2)),
        new DateTime(2026, 12, 29, 10, 30, 0, DateTimeKind.Utc));

    public static Link Link(string type, Item from, Item to, bool suspect = false) => new(
        Guid.NewGuid(), type, new LinkEnd(from.Id, from.Type, from.Version), new LinkEnd(to.Id, to.Type, suspect ? 2 : 1), suspect, 1);

    public static ProjectData Data(Item[] items, params Link[] links) => new("WREQ", Workflow, items, links);
}
