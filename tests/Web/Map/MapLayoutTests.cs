using Wreq.Web.Api;
using Wreq.Web.Map;
using static Wreq.Web.Tests.TestData;

namespace Wreq.Web.Tests.Map;

public class MapLayoutTests
{
    private readonly Item _search = Item("requirement", "Search", "~/items");
    private readonly Item _create = Item("requirement", "Create", "~/items");
    private readonly Item _export = Item("requirement", "Export", "~/planned");
    private readonly Item _byPath = Item("acceptanceCriterion", "By path", "~/items");
    private readonly Item _byText = Item("acceptanceCriterion", "By text", "~/items");
    private readonly Item _test = Item("behavioralTest", "Finds it", "~/items");
    private readonly MapState _state = new();
    private readonly ProjectData _data;

    public MapLayoutTests() => _data = Data(
        [_search, _create, _export, _byPath, _byText, _test],
        Link("verifies", _byPath, _search, suspect: true),
        Link("verifies", _byText, _search),
        Link("tests", _test, _byPath),
        Link("derivesFrom", _export, _search));

    [Fact]
    public void Item_types_stand_in_columns_and_types_without_links_apart()
    {
        var map = MapLayout.Create(_data, _state);

        Assert.Equal(["requirement", "acceptanceCriterion", "behavioralTest"], map.Types.Select(t => t.Type.Name));
        Assert.Equal([110, 520, 930], map.Types.Select(t => t.X));
        Assert.Equal([3, 2, 1], map.Types.Select(t => t.Count));
        Assert.Equal("testPlan", Assert.Single(map.OtherTypes).Type.Name);
        Assert.Equal(3, map.Arrows.Count);
    }

    [Fact]
    public void Closed_paths_show_counts_and_no_lines()
    {
        var map = MapLayout.Create(_data, _state);

        Assert.Equal([("~/items", 2, 1), ("~/planned", 1, 0)], map.Paths.Select(p => (p.Path, p.Count, p.Suspects)));
        Assert.Empty(map.Items);
        Assert.Empty(map.Lines);
    }

    [Fact]
    public void An_open_path_shows_its_items_with_a_note_of_what_is_below()
    {
        _state.Toggle("~/items");

        var map = MapLayout.Create(_data, _state);

        Assert.Equal([(_search, 2, true), (_create, 0, false)], map.Items.Select(b => (b.Item, b.Children, b.SuspectBelow)));
    }

    [Fact]
    public void An_open_item_has_its_criteria_on_the_right_with_their_links()
    {
        _state.Toggle("~/items");
        _state.Toggle(_search.Id);

        var map = MapLayout.Create(_data, _state, selected: _byText.Id);

        var parent = map.Items.Single(b => b.Item == _search);
        var first = map.Items.Single(b => b.Item == _byPath);
        Assert.Equal((parent.X + MapLayout.ColumnStep, parent.Y), (first.X, first.Y));
        Assert.True(first.Suspect);
        Assert.Equal([_byText.Id], map.Items.Where(b => b.Item.Type == "acceptanceCriterion" && !b.Suspect).Select(b => b.Item.Id));
        Assert.Equal(2, map.Lines.Count); // the two criteria
        Assert.Single(map.Lines, l => l.Suspect);
        Assert.True(map.Lines[^1].Highlighted);
    }

    [Fact]
    public void Boxes_never_overlap_when_everything_is_open()
    {
        _state.OpenUpTo(_data, "behavioralTest");

        var map = MapLayout.Create(_data, _state);

        Assert.Equal(_data.Items.Count, map.Items.Count);
        foreach (var column in map.Items.GroupBy(b => b.Item.Type))
        {
            var tops = column.Select(b => b.Y).Order().ToList();
            Assert.All(tops.Zip(tops.Skip(1)), pair => Assert.True(pair.Second - pair.First >= MapLayout.ItemHeight));
        }

        Assert.True(map.Height > map.Items.Max(b => b.Y) + MapLayout.ItemHeight);
        Assert.True(map.Width > map.Items.Max(b => b.X) + MapLayout.BoxWidth);
    }

    [Fact]
    public void A_criterion_of_two_requirements_is_placed_once_with_both_links()
    {
        var data = Data([_search, _create, _byPath], Link("verifies", _byPath, _search), Link("verifies", _byPath, _create));
        _state.OpenUpTo(data, "acceptanceCriterion");

        var map = MapLayout.Create(data, _state);

        Assert.Single(map.Items, b => b.Item == _byPath);
        Assert.Equal(2, map.Lines.Count);
    }

    [Fact]
    public void Derived_items_are_indented_under_their_source_in_the_same_path()
    {
        var (deeper, other) = (Item("requirement", "Deeper", "~/items"), Item("requirement", "Other", "~/items"));
        var data = Data([deeper, _create, other, _search, _byPath],
            Link("derivesFrom", deeper, _create), Link("derivesFrom", _create, _search), Link("verifies", _byPath, _search));
        _state.OpenUpTo(data, "acceptanceCriterion");

        var map = MapLayout.Create(data, _state);

        var requirements = map.Items.Where(b => b.Item.Type == "requirement").ToList();
        Assert.Equal([(other, null), (_search, null), (_create, _search), (deeper, _create)], requirements.Select(b => (b.Item, b.Under)));
        Assert.Equal([110, 110, 134, 158], requirements.Select(b => b.X));
        Assert.Single(requirements.Select(b => b.X + b.Width).Distinct()); // right sides in line
        Assert.Empty(map.Labels);
        Assert.Single(map.Lines); // only the criterion
    }

    [Fact]
    public void A_dashed_line_leads_from_an_item_to_each_one_indented_under_it()
    {
        var (root, first, second, below) = (Item("requirement", "r"), Item("requirement", "1"), Item("requirement", "2"), Item("requirement", "b"));
        _state.Toggle("~/a");

        var map = MapLayout.Create(Tree(root, first, second, below), _state);

        // Boxes at x 110, 134, 158; the lines run halfway each indent, from the bottom of the source to the middle of its last item.
        var y = map.Items.ToDictionary(b => b.Item, b => b.Y);
        Assert.Equal(
            [
                $"M146 {y[first] + 56}V{y[below] + 28}M146 {y[below] + 28}H158",
                $"M122 {y[root] + 56}V{y[second] + 28}M122 {y[first] + 28}H134M122 {y[second] + 28}H134",
            ],
            map.TreeLines);
    }

    [Fact]
    public void A_closed_branch_hides_everything_below_it_and_says_how_much()
    {
        var (root, first, second, below) = (Item("requirement", "r"), Item("requirement", "1"), Item("requirement", "2"), Item("requirement", "b"));
        var data = Tree(root, first, second, below);
        _state.Toggle("~/a");
        Assert.Equal(
            [new Branch(true, 3, 2), new Branch(true, 1, 2), null, null],
            MapLayout.Create(data, _state).Items.Select(b => b.Branch));

        _state.ToggleBranch(first.Id);
        var map = MapLayout.Create(data, _state);
        Assert.Equal([root, first, second], map.Items.Select(b => b.Item));
        Assert.Equal(new Branch(false, 1, 2), map.Items[1].Branch); // the link to its source and the one of its criterion
        Assert.Single(map.TreeLines);

        _state.ToggleBranch(root.Id);
        map = MapLayout.Create(data, _state);
        Assert.Equal([root], map.Items.Select(b => b.Item));
        Assert.Equal(new Branch(false, 3, 2), map.Items[0].Branch);
        Assert.Empty(map.TreeLines);

        _state.ToggleBranch(root.Id);
        Assert.Equal(3, MapLayout.Create(data, _state).Items.Count); // the inner branch is still closed
    }

    [Fact]
    public void A_line_to_a_hidden_item_ends_at_the_box_that_hides_it()
    {
        var (root, derived, other) = (Item("requirement", "r"), Item("requirement", "d"), Item("requirement", "o"));
        var data = Data([root, derived, other, _byPath],
            Link("derivesFrom", derived, root), Link("verifies", _byPath, other), Link("verifies", _byPath, derived));
        _state.OpenUpTo(data, "acceptanceCriterion");
        _state.ToggleBranch(root.Id);

        var map = MapLayout.Create(data, _state);

        Assert.Equal([root, other, _byPath], map.Items.Select(b => b.Item));
        Assert.Contains(map.Lines, l => l.Path.EndsWith($" {map.Items[0].Y + 28}", StringComparison.Ordinal));
        Assert.Contains(map.Lines, l => l.Path.EndsWith($" {map.Items[1].Y + 28}", StringComparison.Ordinal));
    }

    [Fact]
    public void Search_and_selecting_an_item_open_the_closed_branches_they_need()
    {
        var (root, first, second, below) = (Item("requirement", "r"), Item("requirement", "1"), Item("requirement", "2"), Item("requirement", "b"));
        var data = Tree(root, first, second, below);
        _state.Toggle("~/a");
        _state.ToggleBranch(root.Id);
        _state.ToggleBranch(first.Id);

        var found = MapLayout.Create(data, _state, search: "criterion").Items;
        Assert.Equal([below], found.Where(b => b.Item.Type == "requirement").Select(b => b.Item));
        Assert.All(found, b => Assert.Null(b.Branch));

        _state.Reveal(data, data.Children(below).Single());
        Assert.Empty(_state.ClosedBranches);

        _state.ToggleBranch(first.Id);
        _state.Clear();
        Assert.Empty(_state.ClosedBranches);
    }

    [Fact]
    public void A_source_in_another_path_is_named_above_the_item()
    {
        _state.Toggle("~/planned");

        var map = MapLayout.Create(_data, _state);

        var box = Assert.Single(map.Items);
        var label = Assert.Single(map.Labels);
        Assert.Equal((_export, null, _search), (box.Item, box.Under, label.Source));
        Assert.Equal((box.X, box.Y - MapLayout.LabelHeight), (label.X, label.Y));
        Assert.Empty(map.Lines);
    }

    [Fact]
    public void With_two_sources_the_item_is_indented_under_one_and_names_the_other()
    {
        var (first, second, derived) = (Item("requirement", "1"), Item("requirement", "2"), Item("requirement", "3"));
        var data = Data([first, second, derived], Link("derivesFrom", derived, first), Link("derivesFrom", derived, second));
        _state.Toggle("~/a");

        var map = MapLayout.Create(data, _state);

        Assert.Equal([first, derived, second], map.Items.Select(b => b.Item));
        Assert.Equal(first, map.Items[1].Under);
        Assert.Equal(second, Assert.Single(map.Labels).Source);
    }

    [Fact]
    public void Links_within_a_column_have_no_lines_even_for_the_selected_item()
    {
        var (first, second, third) = (Item("requirement", "1"), Item("requirement", "2"), Item("requirement", "3", "~/b"));
        var data = Data([first, second, third, _byPath],
            Link("derivesFrom", second, first), Link("derivesFrom", third, second, suspect: true), Link("verifies", _byPath, second));
        _state.OpenUpTo(data, "acceptanceCriterion");

        var map = MapLayout.Create(data, _state, selected: second.Id);

        Assert.True(Assert.Single(map.Lines).Highlighted); // only the criterion's
        Assert.Single(map.Arrows, a => a.Link.Name == "derivesFrom"); // the item types on top keep their arrow
    }

    [Fact]
    public void A_suspect_source_marks_the_item_and_counts_on_its_closed_path()
    {
        var (source, derived) = (Item("requirement", "1"), Item("requirement", "2", "~/b"));
        var data = Data([source, derived], Link("derivesFrom", derived, source, suspect: true));

        Assert.Equal([0, 1], MapLayout.Create(data, _state).Paths.Select(p => p.Suspects));

        _state.OpenUpTo(data, "requirement");
        Assert.Equal([false, true], MapLayout.Create(data, _state).Items.Select(b => b.Suspect));
    }

    [Fact]
    public void Items_that_derive_from_each_other_in_a_circle_are_all_placed_once()
    {
        var (first, second, self) = (Item("requirement", "1"), Item("requirement", "2"), Item("requirement", "3"));
        var data = Data([first, second, self],
            Link("derivesFrom", first, second), Link("derivesFrom", second, first), Link("derivesFrom", self, self));
        _state.Toggle("~/a");

        var map = MapLayout.Create(data, _state);

        Assert.Equal([first, second, self], map.Items.Select(b => b.Item));
        Assert.Equal([second, self], map.Labels.Select(l => l.Source));

        _state.ToggleBranch(first.Id);
        Assert.Equal([first, self], MapLayout.Create(data, _state).Items.Select(b => b.Item));
        _state.Reveal(data, second);
        Assert.Empty(_state.ClosedBranches);
    }

    [Fact]
    public void Search_opens_the_way_to_a_match_and_hides_the_rest()
    {
        var map = MapLayout.Create(_data, _state, search: "finds");

        Assert.Equal([_search, _byPath, _test], map.Items.Select(b => b.Item));
        Assert.Equal("~/items", Assert.Single(map.Paths).Path);
        Assert.Empty(MapLayout.Create(_data, _state, search: "nothing like it").Paths);
    }

    [Fact]
    public void Reveal_opens_everything_above_an_item()
    {
        _state.Reveal(_data, _test);

        Assert.Contains(_test, MapLayout.Create(_data, _state).Items.Select(b => b.Item));
        Assert.Equal(["~/items"], _state.OpenPaths);
    }

    [Fact]
    public void An_item_without_links_and_an_empty_project_can_be_shown()
    {
        var plan = Item("testPlan", "Plan", "~/docs");
        _state.Toggle("~/docs");

        Assert.Equal([plan], MapLayout.Create(Data([plan]), _state).Items.Select(b => b.Item));
        Assert.Empty(MapLayout.Create(Data([]), _state).Paths);
    }

    // root ← first ← below, root ← second; below has a criterion, and both of its links are suspect.
    private static ProjectData Tree(Item root, Item first, Item second, Item below)
    {
        var criterion = Item("acceptanceCriterion", "Criterion");
        return Data([root, first, second, below, criterion],
            Link("derivesFrom", first, root), Link("derivesFrom", second, root), Link("derivesFrom", below, first, suspect: true),
            Link("verifies", criterion, below, suspect: true));
    }
}
