using System.Text.Json;
using Wreq.Web.Graph;
using Workflow = Wreq.Web.Api.Workflow;

namespace Wreq.Web.Tests.Graph;

public sealed class GraphDataTests
{
    [Fact]
    public void The_project_is_in_the_middle_with_its_paths_and_every_item_is_under_the_one_it_links_to()
    {
        var graph = Read(new SmallProject().With("~/a", "REQ-1", "AC-1").With("~/tests", "BT-1").With("~/b", "REQ-2")
            .Link("verifies", "AC-1", "REQ-1").Link("tests", "BT-1", "AC-1").Link("derivesFrom", "REQ-2", "REQ-1"));

        Assert.Equal(
            ["~/a > Web shop: Branch", "REQ-1 > ~/a: Branch", "AC-1 > REQ-1: Tree", "BT-1 > AC-1: Tree", "REQ-2 > REQ-1: Tree"], LinesOf(graph));

        // Nothing is directly at the other two paths, so they have no branch.
        Assert.Equal(["Web shop: Project", "~/a: Path", "REQ-1: Item", "REQ-2: Item", "AC-1: Item", "BT-1: Item"], graph.Dots.Select(dot => $"{NameOf(graph, dot.Id)}: {dot.Kind}"));
    }

    [Fact]
    public void Only_the_first_link_places_an_item()
    {
        var graph = Read(new SmallProject().With("~/a", "REQ-1", "REQ-2", "SCR-1")
            .Link("implements", "SCR-1", "REQ-2").Link("implements", "SCR-1", "REQ-1", suspect: true));

        Assert.Equal(["SCR-1 > REQ-2: Tree", "SCR-1 > REQ-1: Cross, suspect"], LinesOf(graph).Where(line => line.StartsWith("SCR-1", StringComparison.Ordinal)));
    }

    [Fact]
    public void A_circle_of_links_still_hangs_on_a_path()
    {
        var graph = Read(new SmallProject().With("~/a", "REQ-1", "REQ-2", "REQ-3", "REQ-4").Link("derivesFrom", "REQ-1", "REQ-2")
            .Link("derivesFrom", "REQ-2", "REQ-3").Link("derivesFrom", "REQ-3", "REQ-1").Link("derivesFrom", "REQ-4", "REQ-4"));

        Assert.Equal(
            [
                "~/a > Web shop: Branch", "REQ-3 > ~/a: Branch", "REQ-4 > ~/a: Branch", "REQ-1 > REQ-2: Tree", "REQ-2 > REQ-3: Tree",
                "REQ-3 > REQ-1: Cross", "REQ-4 > REQ-4: Cross",
            ],
            LinesOf(graph));
        Assert.Equal([2, 2, 2, 0], graph.Dots.Where(dot => dot.Kind == DotKind.Item).Select(dot => dot.Size - 6));
    }

    [Fact]
    public void A_dot_is_larger_the_more_items_depend_on_it()
    {
        var graph = Read(new SmallProject().With("~/a", "REQ-1", "REQ-2", "AC-1", "AC-2", "BT-1", "ADR-1").Link("verifies", "AC-1", "REQ-1")
            .Link("verifies", "AC-2", "REQ-1").Link("tests", "BT-1", "AC-1").Link("tests", "BT-1", "AC-2"));

        // A test of two criteria depends on the requirement only once.
        Assert.Equal(
            ["REQ-1 9", "REQ-2 6", "AC-1 2", "AC-2 2", "BT-1 1", "ADR-1 6"],
            graph.Dots.Where(dot => dot.Kind == DotKind.Item).Select(dot => $"{NameOf(graph, dot.Id)} {dot.Size}"));
    }

    [Fact]
    public void Items_of_a_path_have_the_same_color_and_the_eighth_path_has_that_of_the_first()
    {
        var project = new SmallProject().With("~/h", "REQ-8").With("~/a", "REQ-1", "AC-1").With("~/0", "AC-2").Link("verifies", "AC-1", "REQ-8").Link("verifies", "AC-2", "REQ-8");
        foreach (var path in new[] { "b", "c", "d", "e", "f" })
        {
            project.With($"~/{path}", $"ADR-{path[0] - 'a'}");
        }

        var colors = Read(project).Dots.ToDictionary(dot => dot.Name, dot => dot.Color);

        Assert.Equal([null, 1, 1, 1, 2, 0], new[] { "Web shop", "~/a", "REQ-1 Title of REQ-1", "AC-1 Title of AC-1", "~/b", "AC-2 Title of AC-2" }.Select(name => colors[name]));
        Assert.Equal([6, 0, 0], new[] { "~/f", "~/h", "REQ-8 Title of REQ-8" }.Select(name => colors[name]));
    }

    // AC-16
    [Fact]
    public void A_selected_item_stays_bright_with_those_it_is_linked_with()
    {
        var content = new SmallProject().With("~/a", "REQ-1", "REQ-2", "AC-1", "AC-2", "BT-1").Link("verifies", "AC-1", "REQ-1")
            .Link("verifies", "AC-2", "REQ-2").Link("tests", "BT-1", "AC-1").Read();
        var graph = new GraphData(content);

        Assert.Equal(["AC-1", "REQ-1", "BT-1"], Bright("AC-1"));
        Assert.Equal(["REQ-2", "AC-1"], Bright("AC-1", "REQ-2"));
        Assert.Equal(["REQ-2"], Bright(null, "REQ-2"));
        Assert.Empty(graph.Bright(null, [])!);
        Assert.Null(graph.Bright(null, null));

        IEnumerable<string> Bright(string? selected, params string[] found) => graph.Bright(
            selected is null ? null : content[SmallProject.IdOf(selected)],
            found.Length == 0 ? null : [.. found.Select(number => content[SmallProject.IdOf(number)])])!.Select(id => content[id].Number);
    }

    [Fact]
    public void A_new_project_is_only_its_middle()
    {
        var graph = Read(new SmallProject());

        Assert.Equal("Web shop", Assert.Single(graph.Dots).Name);
        Assert.Empty(graph.Lines);
    }

    [Fact]
    public void A_project_that_was_read_again_is_the_same_until_a_dot_or_a_line_is_another_one()
    {
        var project = new SmallProject().With("~/a", "REQ-1", "AC-1").Link("verifies", "AC-1", "REQ-1");
        var graph = Read(project);

        Assert.True(graph.IsLike(Read(project)));
        Assert.True(graph.IsLike(Read(project.Change("REQ-1", item => item with { Status = "approved", Revision = 2 }))));
        Assert.False(graph.IsLike(Read(project.Set("REQ-1", "title", "Another title"))));
        Assert.False(graph.IsLike(Read(new SmallProject().With("~/a", "REQ-1", "AC-1").Link("verifies", "AC-1", "REQ-1", suspect: true))));
    }

    // AC-39
    [Fact]
    public void The_types_and_links_can_be_any()
    {
        var workflow = new Workflow([SmallProject.Type("risk", "RSK"), SmallProject.Type("measure", "MSR")], [new("lowers", "measure", "risk", SuspectOnChange: true, Required: false)]);

        var graph = Read(new SmallProject(workflow).With("~/a", "RSK-1", "MSR-1").Link("lowers", "MSR-1", "RSK-1"));

        Assert.Equal(["~/a > Web shop: Branch", "RSK-1 > ~/a: Branch", "MSR-1 > RSK-1: Tree"], LinesOf(graph));
        Assert.Equal([7, 1], graph.Dots.Where(dot => dot.Kind == DotKind.Item).Select(dot => dot.Size));
    }

    // The script reads these names.
    [Fact]
    public void The_browser_gets_words_for_the_kinds()
    {
        var web = JsonSerializerOptions.Web;

        Assert.Equal("""{"id":"~/a","name":"~/a","kind":"Path","color":0,"size":16}""", JsonSerializer.Serialize(new GraphDot("~/a", "~/a", DotKind.Path, 0, 16), web));
        Assert.Equal("""{"from":"~/a","to":"","kind":"Branch","isSuspect":false}""", JsonSerializer.Serialize(new GraphLine("~/a", "", LineKind.Branch, false), web));
    }

    private static GraphData Read(SmallProject project) => new(project.Read());

    private static IEnumerable<string> LinesOf(GraphData graph) =>
        graph.Lines.Select(line => $"{NameOf(graph, line.From)} > {NameOf(graph, line.To)}: {line.Kind}{(line.IsSuspect ? ", suspect" : "")}");

    private static string NameOf(GraphData graph, string id)
    {
        var dot = graph.Dots.Single(dot => dot.Id == id);
        return dot.Kind == DotKind.Item ? dot.Name.Split(' ')[0] : dot.Name;
    }
}
