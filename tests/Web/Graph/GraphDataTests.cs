using Wreq.Web.Graph;
using static Wreq.Web.Tests.TestData;

namespace Wreq.Web.Tests.Graph;

public class GraphDataTests
{
    [Fact]
    public void Items_hang_under_what_they_link_to_and_the_rest_under_their_path()
    {
        var (search, byKind, export) = (Item("requirement", "Search", "~/done/items"), Item("requirement", "By kind", "~/done/items"), Item("requirement", "Export", "~/planned"));
        var (criterion, plan) = (Item("acceptanceCriterion", "Found", "~/elsewhere"), Item("testPlan", "Plan", "~/planned"));
        var graph = GraphData.Create(Data([search, byKind, export, criterion, plan],
            Link("derivesFrom", byKind, search), Link("derivesFrom", export, search, suspect: true), Link("verifies", criterion, byKind)));

        Assert.Equal(
            [
                new("~", "~/done/items", "branch", false),
                new("~", "~/planned", "branch", false),
                new("~/done/items", Id(search), "branch", false),
                new("~/planned", Id(export), "branch", false),
                new("~/planned", Id(plan), "branch", false),
                new(Id(search), Id(byKind), "tree", false),
                new(Id(search), Id(export), "cross", true), // its source is in another path
                new(Id(byKind), Id(criterion), "tree", false),
            ],
            graph.Links);
        Assert.Equal(
            [
                new("~", "WREQ", "project", 0, -1, 0),
                new("~/done/items", "items", "path", 0, 0, 0),
                new("~/planned", "planned", "path", 0, 1, 0),
                new(Id(search), "Search", "item", 0, 0, 3),
                new(Id(byKind), "By kind", "item", 0, 0, 1),
                new(Id(export), "Export", "item", 0, 1, 0),
                new(Id(criterion), "Found", "item", 1, 0, 0), // in the branch it hangs in, not its own path
                new(Id(plan), "Plan", "item", 0, 1, 0),
            ],
            graph.Nodes);
    }

    [Fact]
    public void Only_the_first_parent_holds_an_item_in_the_tree()
    {
        var (first, second, criterion) = (Item("requirement", "1"), Item("requirement", "2"), Item("acceptanceCriterion", "c"));

        var graph = GraphData.Create(Data([first, second, criterion], Link("verifies", criterion, first), Link("verifies", criterion, second)));

        Assert.Equal(["tree", "cross"], graph.Links.Where(l => l.To == Id(criterion)).Select(l => l.Kind));
    }

    [Fact]
    public void Items_that_derive_from_each_other_in_a_circle_stay_connected_to_the_middle()
    {
        var (first, second, self) = (Item("requirement", "1"), Item("requirement", "2"), Item("requirement", "3"));

        var graph = GraphData.Create(Data([first, second, self],
            Link("derivesFrom", first, second), Link("derivesFrom", second, first), Link("derivesFrom", self, self)));

        Assert.Equal([Id(second), Id(self)], graph.Links.Where(l => l.From == "~/a").Select(l => l.To));
        Assert.Equal([1, 1, 0], graph.Nodes.Where(n => n.Kind == "item").Select(n => n.Weight));
    }

    [Fact]
    public void Paths_have_the_shortest_name_that_tells_them_apart()
    {
        var items = new[] { "~", "~/done/items", "~/done/links", "~/planned/items", "~/items" }.Select(p => Item("requirement", "r", p)).ToArray();

        var names = GraphData.Create(Data(items)).Nodes.Where(n => n.Kind == "path").Select(n => (n.Id, n.Title));

        Assert.Equal(
            [("~", "~"), ("~/done/items", "done/items"), ("~/done/links", "links"), ("~/items", "~/items"), ("~/planned/items", "planned/items")],
            names);
    }

    [Fact]
    public void Lit_is_what_the_search_finds_or_else_the_selected_item_and_its_neighbors()
    {
        var (search, export, criterion) = (Item("requirement", "Search"), Item("requirement", "Export"), Item("acceptanceCriterion", "Found"));
        var data = Data([search, export, criterion], Link("verifies", criterion, search));

        Assert.Null(GraphData.Lit(data, null, " "));
        Assert.Null(GraphData.Lit(data, Guid.NewGuid(), null));
        Assert.Equal([Id(search), Id(criterion)], GraphData.Lit(data, search.Id, null));
        Assert.Equal([Id(export)], GraphData.Lit(data, null, "EXPO"));
        Assert.Equal([Id(search), Id(export)], GraphData.Lit(data, search.Id, "EXPO")); // the selected item stays bright
        Assert.Equal([], GraphData.Lit(data, null, "nothing like it")!);
    }

    private static string Id(Wreq.Web.Api.Item item) => item.Id.ToString();
}
