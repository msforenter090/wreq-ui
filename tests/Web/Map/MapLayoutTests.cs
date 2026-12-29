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
    public void Closed_paths_show_counts_and_one_line_between_them()
    {
        var map = MapLayout.Create(_data, _state);

        Assert.Equal([("~/items", 2, 1), ("~/planned", 1, 0)], map.Paths.Select(p => (p.Path, p.Count, p.Suspects)));
        Assert.Empty(map.Items);
        Assert.Single(map.Lines);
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
        Assert.Equal(3, map.Lines.Count); // two criteria, and the closed path derived from the requirement
        Assert.Single(map.Lines, l => l.Suspect);
        Assert.True(map.Lines[^1].Highlighted);
    }

    [Fact]
    public void Boxes_never_overlap_when_everything_is_open()
    {
        _state.OpenUpTo(_data, "behavioralTest");

        var map = MapLayout.Create(_data, _state);

        Assert.Equal(_data.Items.Count, map.Items.Count);
        foreach (var column in map.Items.GroupBy(b => b.X))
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
}
