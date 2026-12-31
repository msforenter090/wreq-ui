using Wreq.Web.Map;

namespace Wreq.Web.Tests.Map;

public sealed class MapStateTests
{
    private readonly MapState _state = new();
    private readonly ProjectMap _map = new SmallProject()
        .With("~/a", "REQ-1", "REQ-2", "REQ-3", "AC-1", "AC-2", "BT-1").With("~/b", "REQ-4", "AC-3").With("~/screens", "SCR-1", "SCR-2")
        .Link("derivesFrom", "REQ-2", "REQ-1").Link("derivesFrom", "REQ-3", "REQ-2")
        .Link("verifies", "AC-1", "REQ-3").Link("verifies", "AC-2", "REQ-1").Link("verifies", "AC-3", "REQ-4").Link("tests", "BT-1", "AC-1")
        .Link("implements", "SCR-1", "REQ-3").Link("implements", "SCR-1", "REQ-4").Map();

    // AC-5
    [Fact]
    public void To_show_an_item_only_what_is_above_it_is_opened()
    {
        CloseBranches();

        Show("BT-1");

        Assert.Equal("REQ-1 (1 AC)\n  REQ-2\n    REQ-3 | AC-1 [BT-1] | SCR-1 also REQ-4", Drawn());
    }

    [Fact]
    public void An_item_in_several_places_is_shown_in_the_first_one()
    {
        Show("SCR-1");

        Assert.True(Shows("SCR-1"));
        Assert.True(_state.IsOpen("~/a"));
        Assert.False(_state.IsOpen("~/b"));
    }

    [Fact]
    public void To_show_a_derived_item_its_own_branch_stays_as_it_is()
    {
        CloseBranches();

        Show("REQ-2");

        Assert.Equal("REQ-1 (1 AC)\n  REQ-2 + 1 derived", Drawn());
    }

    [Theory]
    [InlineData("screen", "REQ-1 (1 AC)\n  REQ-2\n    REQ-3 | AC-1 (1 BT) | SCR-1 also REQ-4\nREQ-4 | AC-3 | SCR-1 also REQ-3\nSCR-2")]
    [InlineData("requirement", "REQ-1 (1 AC)\n  REQ-2\n    REQ-3 (1 AC, 1 SCR)\nREQ-4 (1 AC, 1 SCR)")]
    [InlineData("decision", "")]
    public void A_type_is_shown_in_every_place(string type, string drawn)
    {
        CloseBranches();

        _state.ShowAll(_map, type);

        Assert.Equal(drawn, Drawn());
    }

    [Fact]
    public void Everything_can_be_closed_at_once()
    {
        _state.ShowAll(_map, "behavioralTest");
        CloseBranches();
        _state.MakeLarger();

        _state.CloseAll();

        Assert.Equal("", Drawn());
        Assert.Equal(120, _state.Zoom);

        // A path that is opened again looks as it did the first time.
        _state.Toggle("~/a");
        Assert.Equal("REQ-1 (1 AC)\n  REQ-2\n    REQ-3 (1 AC, 1 SCR)", Drawn());
        _state.Toggle("~/a");
        Assert.Equal("", Drawn());
    }

    // AC-10
    [Fact]
    public void The_size_is_between_40_and_160_percent()
    {
        Assert.Equal([80, 60, 40, 40], Sizes(_state.MakeSmaller, 4));
        Assert.Equal((false, true), (_state.CanBeSmaller, _state.CanBeLarger));

        Assert.Equal([60, 80, 100, 120, 140, 160, 160], Sizes(_state.MakeLarger, 7));
        Assert.Equal((true, false), (_state.CanBeSmaller, _state.CanBeLarger));

        IEnumerable<int> Sizes(Action change, int times)
        {
            var sizes = new List<int>();
            for (var time = 0; time < times; time++)
            {
                change();
                sizes.Add(_state.Zoom);
            }

            return sizes;
        }
    }

    private void Show(string number) => _state.Show(_map, _map.Content[SmallProject.IdOf(number)]);

    private bool Shows(string number) => MapLayout.Of(_map, _state).Shows(_map.Content[SmallProject.IdOf(number)]);

    private void CloseBranches()
    {
        _state.ToggleBranch(_map.Content[SmallProject.IdOf("REQ-1")]);
        _state.ToggleBranch(_map.Content[SmallProject.IdOf("REQ-2")]);
    }

    private string Drawn() => MapText.Of(MapLayout.Of(_map, _state));
}
