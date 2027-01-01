using Wreq.Web.Map;

namespace Wreq.Web.Tests.Map;

/// <summary>
/// The map is compared as text. A line is an item, and what is indented under it. <c>|</c> is before the items on its right,
/// <c>!</c> marks a suspect link to its place, and <c>^</c> a label.
/// </summary>
public sealed class MapLayoutTests
{
    private readonly MapState _state = new();

    [Fact]
    public void Paths_start_closed_and_each_one_is_before_those_below_it()
    {
        var map = new SmallProject().With("~/b", "REQ-1").With("~/a-x", "REQ-2").With("~/a/c", "REQ-3").With("~/a", "ADR-1").With("~", "REQ-4").Map();

        Assert.Equal(["~", "~/a", "~/a/c", "~/a-x", "~/b"], MapLayout.Of(map, _state).Paths.Select(path => path.Path));
        Assert.All(MapLayout.Of(map, _state).Paths, path => Assert.False(path.IsOpen));
    }

    // AC-4, AC-73
    [Fact]
    public void An_open_item_has_those_that_link_to_it_on_its_right()
    {
        var map = new SmallProject().With("~", "REQ-1", "REQ-2", "AC-1", "AC-2", "SCR-1", "BT-1")
            .Link("implements", "SCR-1", "REQ-1").Link("verifies", "AC-2", "REQ-1").Link("verifies", "AC-1", "REQ-1", suspect: true).Link("tests", "BT-1", "AC-1")
            .Map();

        _state.Toggle("~");
        Assert.Equal("REQ-1 (2 AC, 1 SCR, suspect)\nREQ-2", Drawn(map));

        Open("REQ-1", map);
        Assert.Equal("REQ-1 | AC-1! (1 BT) | AC-2 | SCR-1\nREQ-2", Drawn(map));

        Open("AC-1", map);
        Assert.Equal("REQ-1 | AC-1! [BT-1] | AC-2 | SCR-1\nREQ-2", Drawn(map));

        _state.Close(map.Content[SmallProject.IdOf("REQ-1")]);
        _state.Open(map.Content[SmallProject.IdOf("REQ-2")]);
        Assert.Equal("REQ-1 (2 AC, 1 SCR, suspect)\nREQ-2", Drawn(map));
    }

    // AC-6
    [Fact]
    public void Derived_items_of_the_same_path_are_indented_and_the_others_are_named()
    {
        var map = new SmallProject().With("~/a", "REQ-1", "REQ-2", "REQ-3", "REQ-4").With("~/b", "REQ-5")
            .Link("derivesFrom", "REQ-2", "REQ-1").Link("derivesFrom", "REQ-3", "REQ-2", suspect: true)
            .Link("derivesFrom", "REQ-3", "REQ-1", suspect: true).Link("derivesFrom", "REQ-4", "REQ-5").Link("derivesFrom", "REQ-4", "REQ-1").Map();

        _state.Toggle("~/a");

        Assert.Equal(
            """
            REQ-1
              REQ-2
                REQ-3! ^Derived from REQ-1!
              REQ-4 ^Derived from REQ-5
            """,
            Drawn(map));
    }

    // AC-7
    [Fact]
    public void A_closed_branch_says_how_many_are_derived_however_deep()
    {
        var map = new SmallProject().With("~", "REQ-1", "REQ-2", "REQ-3", "REQ-4", "AC-1")
            .Link("derivesFrom", "REQ-2", "REQ-1", suspect: true).Link("derivesFrom", "REQ-3", "REQ-2").Link("derivesFrom", "REQ-4", "REQ-1")
            .Link("verifies", "AC-1", "REQ-3", suspect: true).Map();
        _state.Toggle("~");

        _state.ToggleBranch(map.Content[SmallProject.IdOf("REQ-1")]);
        Assert.Equal("REQ-1 + 3 derived, 2 suspect", Drawn(map));

        _state.ToggleBranch(map.Content[SmallProject.IdOf("REQ-1")]);
        _state.ToggleBranch(map.Content[SmallProject.IdOf("REQ-2")]);
        Assert.Equal("REQ-1\n  REQ-2! + 1 derived, 1 suspect\n  REQ-4", Drawn(map));

        // The items of an open branch say it themselves.
        Assert.Equal((true, 3, 0), MapLayout.Of(map, _state).Paths[0].Items[0].Branch is { } open ? (open.IsOpen, open.Count, open.Suspect) : default);
    }

    [Fact]
    public void After_five_steps_nothing_is_indented_further()
    {
        var project = new SmallProject().With("~", [.. Enumerable.Range(1, 8).Select(number => $"REQ-{number}")]);
        for (var number = 2; number <= 8; number++)
        {
            project.Link("derivesFrom", $"REQ-{number}", $"REQ-{number - 1}");
        }

        _state.Toggle("~");
        var depths = new List<int>();
        for (var row = MapLayout.Of(project.Map(), _state).Paths[0].Items[0]; row is not null; row = row.Branch?.Items[0])
        {
            depths.Add(row.Depth);
        }

        Assert.Equal([0, 1, 2, 3, 4, 5, 5, 5], depths);
    }

    // AC-9, AC-73
    [Fact]
    public void A_closed_path_counts_everything_once()
    {
        var map = new SmallProject().With("~/a", "REQ-1", "REQ-2", "AC-1", "AC-2", "BT-1").With("~/b", "REQ-3").With("~/screens", "SCR-1")
            .Link("derivesFrom", "REQ-2", "REQ-1", suspect: true)
            .Link("derivesFrom", "REQ-2", "REQ-3", suspect: true)
            .Link("implements", "SCR-1", "REQ-1", suspect: true).Link("implements", "SCR-1", "REQ-2").Link("implements", "SCR-1", "REQ-3")
            .Link("verifies", "AC-1", "REQ-1").Link("verifies", "AC-1", "REQ-2")
            .Link("verifies", "AC-2", "REQ-2")
            .Link("tests", "BT-1", "AC-1", suspect: true).Map();

        Assert.Equal(
            [("~/a", new Hidden("2 REQ, 2 AC, 1 SCR, 1 BT", 4)), ("~/b", new Hidden("1 REQ, 1 SCR", 0))],
            MapLayout.Of(map, _state).Paths.Select(path => (path.Path, path.Hidden!)));
    }

    // AC-72
    [Fact]
    public void An_item_with_several_targets_is_beside_each_of_them_and_names_the_others()
    {
        var map = new SmallProject().With("~", "REQ-1", "REQ-2", "REQ-3").With("~/screens", "SCR-1", "SCR-2")
            .Link("implements", "SCR-1", "REQ-1", suspect: true).Link("implements", "SCR-1", "REQ-3").Map();
        _state.Toggle("~");
        _state.Toggle("~/screens");
        Open("REQ-1", map);
        Open("REQ-3", map);

        // The other screen links to nothing. So it is in the row of its path, but in the column of the screens.
        Assert.Equal("REQ-1 | SCR-1! also REQ-3\nREQ-2\nREQ-3 | SCR-1 also REQ-1\nSCR-2", Drawn(map));
        Assert.Equal((0, 1), (Boxes(map)["REQ-1"].Column, Boxes(map)["SCR-2"].Column));
    }

    // It could not be seen at all if it were indented under something that is not in a row.
    [Fact]
    public void An_item_that_derives_from_one_beside_another_item_is_in_the_row()
    {
        var workflow = SmallProject.Usual with { LinkTypes = [.. SmallProject.Usual.LinkTypes, new("extends", "screen", "screen", SuspectOnChange: true, Required: false)] };
        var map = new SmallProject(workflow).With("~", "REQ-1", "SCR-1", "SCR-2", "SCR-3")
            .Link("implements", "SCR-1", "REQ-1").Link("extends", "SCR-2", "SCR-1").Link("extends", "SCR-3", "SCR-2").Link("extends", "SCR-1", "SCR-3").Map();
        _state.Toggle("~");
        Open("REQ-1", map);

        Assert.Equal("REQ-1 | SCR-1 ^Extends SCR-3\nSCR-2 ^Extends SCR-1\n  SCR-3", Drawn(map));
    }

    [Fact]
    public void Two_links_between_the_same_items_make_one_box()
    {
        var workflow = SmallProject.Usual with { LinkTypes = [.. SmallProject.Usual.LinkTypes, new("mentions", "screen", "requirement", SuspectOnChange: true, Required: false)] };
        var map = new SmallProject(workflow).With("~", "REQ-1", "SCR-1")
            .Link("implements", "SCR-1", "REQ-1").Link("mentions", "SCR-1", "REQ-1", suspect: true).Map();
        _state.Toggle("~");
        Assert.Equal("REQ-1 (1 SCR, suspect)", Drawn(map));

        Open("REQ-1", map);

        Assert.Equal("REQ-1 | SCR-1!", Drawn(map));
    }

    [Fact]
    public void Items_that_derive_from_each_other_in_a_circle_can_all_be_seen()
    {
        var map = new SmallProject().With("~", "REQ-1", "REQ-2", "REQ-3")
            .Link("derivesFrom", "REQ-1", "REQ-2").Link("derivesFrom", "REQ-2", "REQ-3").Link("derivesFrom", "REQ-3", "REQ-1").Map();
        _state.Toggle("~");

        Assert.Equal("REQ-3 ^Derived from REQ-1\n  REQ-2\n    REQ-1", Drawn(map));
    }

    // AC-39: this workflow has nothing in common with that of wreq.
    [Fact]
    public void The_columns_follow_from_the_workflow()
    {
        var workflow = SmallProject.WorkflowOf(
            [SmallProject.Type("probe", "P"), SmallProject.Type("risk", "R"), SmallProject.Type("measure", "M"), SmallProject.Type("note", "N")],
            [
                new("checks", "probe", "measure", SuspectOnChange: true, Required: false),
                new("finds", "probe", "risk", SuspectOnChange: true, Required: false),
                new("reduces", "measure", "risk", SuspectOnChange: true, Required: true),
                new("replaces", "measure", "measure", SuspectOnChange: true, Required: false),
                new("contradicts", "measure", "measure", SuspectOnChange: true, Required: false),
            ]);
        var map = new SmallProject(workflow).With("~", "P-1", "P-2", "R-1", "M-1", "M-2", "M-3", "N-1")
            .Link("reduces", "M-1", "R-1").Link("replaces", "M-1", "M-2").Link("checks", "P-1", "M-1").Link("finds", "P-2", "R-1")
            .Link("contradicts", "M-3", "M-2").Link("replaces", "M-3", "M-2").Map();
        _state.Toggle("~");
        Open("R-1", map);
        Open("M-1", map);

        Assert.Equal([2, 0, 1, 0], workflow.ItemTypes.Select(type => map.ColumnOf(type.Name)));
        Assert.Equal("R-1 | P-2 | M-1 ^Replaces M-2 [P-1]\nM-2\n  M-3 ^Contradicts M-2\nN-1", Drawn(map));
        Assert.Equal((2, 1), (Boxes(map)["R-1"].Linked[0].Column, Boxes(map)["M-2"].Column));
    }

    [Fact]
    public void A_link_that_leads_to_a_later_column_is_named()
    {
        var workflow = SmallProject.WorkflowOf(
            [SmallProject.Type("a", "A"), SmallProject.Type("b", "B"), SmallProject.Type("c", "C")],
            [new("toB", "a", "b", SuspectOnChange: true, Required: true), new("toC", "b", "c", SuspectOnChange: true, Required: true), new("toA", "c", "a", SuspectOnChange: true, Required: false)]);
        var map = new SmallProject(workflow).With("~", "A-1", "B-1", "C-1")
            .Link("toB", "A-1", "B-1").Link("toC", "B-1", "C-1").Link("toA", "C-1", "A-1", suspect: true).Map();
        Assert.Equal(1, MapLayout.Of(map, _state).Paths.Single().Hidden!.Suspect);

        _state.ShowAll(map, map.Items);

        Assert.Equal("C-1 ^To a A-1! | B-1 [A-1]", Drawn(map));
    }

    private void Open(string number, ProjectMap map) => _state.Open(map.Content[SmallProject.IdOf(number)]);

    private Dictionary<string, MapBox> Boxes(ProjectMap map) =>
        MapLayout.Of(map, _state).Paths.SelectMany(path => path.Items).ToDictionary(row => row.Box.Item.Number, row => row.Box);

    // AC-13
    [Theory]
    [InlineData("AC-2", "REQ-1 | AC-2")]
    [InlineData("BT-1", "REQ-1\n  REQ-2! | AC-1! [BT-1]")]
    [InlineData("SCR-1", "REQ-1\n  REQ-2! | SCR-1 also REQ-4\nREQ-4 | SCR-1 also REQ-2")]
    [InlineData("REQ-3", "REQ-1\n  REQ-2!\n    REQ-3 ^Derived from REQ-4")]
    [InlineData("REQ-1 AC-1", "REQ-1\n  REQ-2! | AC-1!")]
    [InlineData("", "")]
    public void Only_what_was_found_and_the_way_to_it_is_shown(string found, string drawn)
    {
        var map = new SmallProject().With("~/a", "REQ-1", "REQ-2", "REQ-3", "AC-1", "AC-2", "BT-1").With("~/b", "REQ-4", "REQ-5").With("~/c", "ADR-1")
            .Link("derivesFrom", "REQ-2", "REQ-1", suspect: true).Link("derivesFrom", "REQ-3", "REQ-2").Link("derivesFrom", "REQ-3", "REQ-4")
            .Link("verifies", "AC-1", "REQ-2", suspect: true).Link("verifies", "AC-2", "REQ-1").Link("tests", "BT-1", "AC-1")
            .Link("implements", "SCR-1", "REQ-2").Link("implements", "SCR-1", "REQ-4").With("~/screens", "SCR-1").Map();
        var items = found.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(number => map.Content[SmallProject.IdOf(number)]).ToList();

        var only = map.Only(items);
        _state.ShowAll(only, items);

        Assert.Equal(drawn, Drawn(only));
        Assert.Equal(drawn.Length == 0 ? 0 : drawn.Contains("REQ-4 |", StringComparison.Ordinal) ? 2 : 1, only.Paths.Count);

        // What is closed again counts only what can be opened. The whole map stays as it was.
        _state.CloseAll();
        Assert.All(MapLayout.Of(only, _state).Paths.Where(_ => found == "AC-2"), path => Assert.Equal("1 REQ, 1 AC", path.Hidden!.Items));
        Assert.Equal("3 REQ, 2 AC, 1 SCR, 1 BT", MapLayout.Of(map, _state).Paths[0].Hidden!.Items);
    }

    private string Drawn(ProjectMap map) => MapText.Of(MapLayout.Of(map, _state));
}

public static class MapText
{
    public static string Of(MapLayout layout) => string.Join('\n', layout.Paths.SelectMany(path => path.Items).SelectMany(row => Lines(row, "")));

    private static IEnumerable<string> Lines(TreeRow row, string space)
    {
        var closed = row.Branch is { IsOpen: false } branch ? $" + {branch.Count} derived{(branch.Suspect > 0 ? $", {branch.Suspect} suspect" : "")}" : "";
        var linked = string.Concat(row.Box.Linked.Select(box => $" | {WithLinked(box)}"));
        return [space + Text(row.Box) + closed + linked, .. (row.Branch?.Items ?? []).SelectMany(derived => Lines(derived, space + "  "))];
    }

    private static string WithLinked(MapBox box) =>
        Text(box) + (box.Linked.Count > 0 ? $" [{string.Join(", ", box.Linked.Select(WithLinked))}]" : "");

    private static string Text(MapBox box) => string.Concat(
        box.Item.Number,
        box.IsSuspect ? "!" : "",
        string.Concat(box.Labels.Select(label => $" ^{label.Words} {label.Target.Number}{(label.IsSuspect ? "!" : "")}")),
        box.AlsoLinkedTo.Count > 0 ? $" also {string.Join(", ", box.AlsoLinkedTo)}" : "",
        box.Hidden is { } hidden ? $" ({hidden.Items}{(hidden.Suspect > 0 ? ", suspect" : "")})" : "");
}
