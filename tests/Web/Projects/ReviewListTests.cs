using Wreq.Web.Api;
using Wreq.Web.Projects;

namespace Wreq.Web.Tests.Projects;

public sealed class ReviewListTests
{
    // AC-1 links to two items, and REQ-2 is at both ends.
    private readonly SmallProject _project = new SmallProject()
        .With("~", "REQ-1", "REQ-2", "REQ-3", "AC-1", "AC-2", "AC-3")
        .Link("verifies", "AC-2", "REQ-2", suspect: true).Link("verifies", "AC-1", "REQ-2", suspect: true)
        .Link("verifies", "AC-1", "REQ-1", suspect: true).Link("derivesFrom", "REQ-2", "REQ-1", suspect: true)
        .Link("verifies", "AC-3", "REQ-3");

    [Fact]
    public void The_links_of_one_changed_item_are_together() =>
        Assert.Equal(["REQ-2 REQ-1", "AC-1 REQ-1", "AC-1 REQ-2", "AC-2 REQ-2"], Names(Of("")));

    // When the address names no link, what is selected is at the start of it if possible: that item has to be looked at.
    [Theory]
    [InlineData("", "REQ-2 REQ-1")]
    [InlineData("REQ-1", "REQ-2 REQ-1")]
    [InlineData("REQ-2", "REQ-2 REQ-1")]
    [InlineData("AC-1", "AC-1 REQ-1")]
    [InlineData("AC-2", "AC-2 REQ-2")]
    [InlineData("REQ-3", "REQ-2 REQ-1")]
    public void It_opens_with_a_link_of_the_selected_item(string selected, string open) => Assert.Equal(open, NameOf(Of(selected).Open!));

    [Fact]
    public void A_link_in_the_address_is_open_whatever_is_selected_or_found()
    {
        var link = _project.LinkOf("AC-3", "REQ-3");
        var content = _project.Read();

        var list = ReviewList.Of(content, new("SHOP") { Link = link.Id.ToString(), Item = SmallProject.IdOf("AC-1").ToString() }, content.Search("REQ-1"));

        Assert.Equal(link, list.Open);
        Assert.Equal(["REQ-2 REQ-1", "AC-1 REQ-1"], Names(list));
        Assert.Null(ReviewList.Of(content, new("SHOP") { Link = "nothing" }, null).Open);
    }

    [Theory]
    [InlineData("REQ-2 REQ-1", "AC-1 REQ-1")]
    [InlineData("AC-1 REQ-1", "AC-1 REQ-2")]
    [InlineData("AC-2 REQ-2", "REQ-2 REQ-1")]
    public void After_a_link_comes_the_next_one_and_after_the_last_the_first(string confirmed, string next) => Assert.Equal(next, After(confirmed, confirmed));

    // Somebody else reviews too.
    [Theory]
    [InlineData("AC-2 REQ-2", "REQ-2 REQ-1", "AC-1 REQ-1", "AC-1 REQ-2")]
    [InlineData(null, "REQ-2 REQ-1", "AC-1 REQ-1", "AC-1 REQ-2", "AC-2 REQ-2")]
    public void What_others_have_confirmed_is_left_out(string? next, params string[] confirmed) => Assert.Equal(next, After(confirmed[0], confirmed));

    [Fact]
    public void After_a_link_that_is_not_in_the_list_comes_the_first()
    {
        var list = Of("");

        Assert.Equal("REQ-2 REQ-1", NameOf(list.After(_project.LinkOf("AC-3", "REQ-3"), list)!));
    }

    private string? After(string confirmed, params string[] gone)
    {
        var before = Of("");
        var link = before.Links.Single(link => NameOf(link) == confirmed);
        foreach (var ends in gone.Select(name => name.Split(' ')))
        {
            _project.ChangeLink(ends[0], ends[1], link => link with { Suspect = false });
        }

        return before.After(link, Of("")) is { } next ? NameOf(next) : null;
    }

    private ReviewList Of(string selected) =>
        ReviewList.Of(_project.Read(), new("SHOP") { Item = selected == "" ? null : SmallProject.IdOf(selected).ToString() }, null);

    private IEnumerable<string> Names(ReviewList list) => list.Links.Select(NameOf);

    private string NameOf(Link link)
    {
        var content = _project.Read();
        return $"{content[link.From.Id].Number} {content[link.To.Id].Number}";
    }
}
