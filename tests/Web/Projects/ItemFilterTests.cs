using Wreq.Web.Projects;

namespace Wreq.Web.Tests.Projects;

public sealed class ItemFilterTests
{
    private readonly ProjectContent _content = new SmallProject()
        .With("~/functional/map", "REQ-1", "AC-1").With("~/functional/items", "REQ-2").With("~/functional", "REQ-3")
        .With("~/functional-old", "REQ-4").With("~/non-functional/map", "REQ-5", "SCR-1")
        .Set("REQ-1", "text", "Which **kind** of map is drawn").Set("REQ-1", "rationale", "It says more than a list")
        .Set("REQ-2", "text", "A list of all").Set("REQ-2", "kind", "functional")
        .Link("verifies", "AC-1", "REQ-1").Link("derivesFrom", "REQ-3", "REQ-2").Read();

    // AC-11
    [Theory]
    [InlineData("~/functional", "REQ-1 REQ-2 REQ-3 AC-1")]
    [InlineData("~/functional/map", "REQ-1 AC-1")]
    [InlineData("~", "REQ-1 REQ-2 REQ-3 REQ-4 REQ-5 AC-1 SCR-1")]
    [InlineData("~/func", "")]
    public void A_path_has_everything_below_it_and_nothing_beside_it(string path, string found) =>
        Assert.Equal(found, Filter(new("SHOP") { Path = path }));

    // AC-14
    [Fact]
    public void Items_that_nothing_links_to_are_found()
    {
        // That REQ-3 derives from REQ-2 says nothing about how REQ-2 is checked. A screen is not at the start of a chain.
        Assert.Equal("REQ-2 REQ-3 REQ-4 REQ-5", Filter(new("SHOP") { Unlinked = true }));
    }

    [Fact]
    public void Everything_can_be_combined()
    {
        var address = new ProjectAddress("SHOP") { Path = "~/functional", Search = "list" };
        Assert.Equal("REQ-1 REQ-2", Filter(address));
        Assert.Equal("REQ-2", Filter(address with { Unlinked = true }));
        Assert.Equal("REQ-1 REQ-2", Filter(address with { Type = "requirement" }));
        Assert.Equal("", Filter(address with { Type = "screen" }));
    }

    // AC-12
    [Theory]
    [InlineData("KIND", "REQ-1")]
    [InlineData("list map", "REQ-1")]
    [InlineData("  map   DRAWN ", "REQ-1")]
    [InlineData("title of req", "REQ-1 REQ-2 REQ-3 REQ-4 REQ-5")]
    [InlineData("req-1", "REQ-1")]
    [InlineData("req-", "REQ-1 REQ-2 REQ-3 REQ-4 REQ-5")]
    [InlineData("list screen", "")]
    [InlineData("functional", "")]
    [InlineData(" ", "REQ-1 REQ-2 REQ-3 REQ-4 REQ-5 AC-1 SCR-1")]
    public void All_words_have_to_be_in_the_title_or_the_texts_in_any_order(string words, string found) =>
        Assert.Equal(found, Filter(new("SHOP") { Search = words }));

    // As in the API: a number is found as a whole, even when no text has it.
    [Theory]
    [InlineData("SCR-1", "SCR-1")]
    [InlineData("scr-1", "SCR-1")]
    [InlineData("scr-", "")]
    public void An_item_is_found_by_its_number(string words, string found)
    {
        var content = new SmallProject().With("~", "SCR-1", "SCR-10").Set("SCR-1", "title", "One").Set("SCR-10", "title", "Ten").Read();

        Assert.Equal(found, string.Join(' ', content.Search(words).Select(item => item.Number)));
    }

    // AC-35
    [Theory]
    [InlineData("list", "requirement", "REQ-2 REQ-1")]
    [InlineData("LIST one", "requirement", "REQ-2")]
    [InlineData("req-3", "requirement", "REQ-3")]
    [InlineData("list", "screen", "")]
    public void Items_to_link_to_have_the_right_type_and_those_found_by_their_title_come_first(string words, string type, string found)
    {
        var content = new SmallProject().With("~", "REQ-1", "REQ-2", "REQ-3", "SCR-1")
            .Set("REQ-1", "text", "A list of all").Set("REQ-2", "title", "All in one list").Read();

        Assert.Equal(found, string.Join(' ', content.Search(words, type).Select(item => item.Number)));
    }

    private string Filter(ProjectAddress address) => string.Join(' ', _content.Filter(address).Select(item => item.Number));
}
