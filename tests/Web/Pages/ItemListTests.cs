using Bunit;
using Microsoft.AspNetCore.Components.Routing;
using NSubstitute;
using Wreq.Web.Api;

namespace Wreq.Web.Tests.Pages;

public sealed class ItemListTests : PageTest
{
    private static readonly Guid _req1 = SmallProject.IdOf("REQ-1");

    private readonly SmallProject _project = new SmallProject()
        .With("~/functional/map", "REQ-1", "AC-1").With("~/functional/items", "REQ-2").With("~/non-functional/map", "REQ-3")
        .Set("REQ-2", "text", "Something else").Change("REQ-2", item => item with { Version = 3, Status = "approved" })
        .Link("verifies", "AC-1", "REQ-1", suspect: true);

    // REQ-8
    [Fact]
    public void The_list_is_next_to_a_tree_of_the_paths()
    {
        var page = Open("/items");

        Assert.Equal(["~ 4", "functional 3", "items 1", "map 2", "non-functional 1", "map 1"], Texts(page, ".paths a"));
        Assert.Equal("~", page.Find(".paths [aria-current] span").TextContent);
        Assert.Equal(["Number", "Title", "Type", "Status", "Version"], Texts(page, "th"));
        Assert.Equal(
            [
                "REQ-1 Title of REQ-1 1 suspect Requirement draft 1",
                "REQ-2 Title of REQ-2 No acceptance criterion or screen Requirement approved 3",
                "REQ-3 Title of REQ-3 No acceptance criterion or screen Requirement draft 1",
                "AC-1 Title of AC-1 1 suspect Acceptance criterion draft 1",
            ],
            Texts(page, "tbody tr"));
        Assert.Equal("4 of 4 items", page.Find(".limits [role=status]").TextContent);
        Assert.Equal("Items", page.Find(".tabs [aria-current=page]").TextContent);
    }

    // AC-11
    [Fact]
    public void A_path_in_the_tree_limits_the_list()
    {
        var page = Open("/items");

        Follow(page, "functional 3", ".paths");

        Assert.Equal("/projects/SHOP/items?path=~/functional", Address);
        Assert.Equal(["REQ-1", "REQ-2", "AC-1"], Texts(page, "tbody code"));
        Assert.Equal("functional", page.Find(".paths [aria-current] span").TextContent);

        Follow(page, "~ 4", ".paths");
        Assert.Equal("/projects/SHOP/items", Address);
    }

    // AC-14
    [Fact]
    public async Task Path_type_search_and_what_is_not_linked_yet_are_combined()
    {
        var page = Open("/items?path=~/functional");

        page.Find("select").Change("requirement");
        Assert.Equal(["REQ-1", "REQ-2"], Texts(page, "tbody code"));

        page.Find("[type=checkbox]").Change(true);
        Assert.Equal(["REQ-2"], Texts(page, "tbody code"));

        await SearchAsync(page, "nothing");
        Assert.Equal("/projects/SHOP/items?path=~/functional&type=requirement&unlinked=true&q=nothing", Address);
        Assert.Empty(page.FindAll("table"));
        Assert.Equal("0 of 4 items", page.Find(".limits [role=status]").TextContent);

        Follow(page, "Show all items");
        Assert.Equal("/projects/SHOP/items", Address);
        Assert.Equal(4, page.FindAll("tbody tr").Count);
        Assert.Equal(["All types", "Requirement", "Acceptance criterion", "Screen", "Behavioral test", "Decision"], Texts(page, "option"));
    }

    [Fact]
    public void Limits_can_be_taken_away_one_by_one()
    {
        var page = Open("/items?type=requirement&unlinked=true");

        page.Find("select").Change("");
        page.Find("[type=checkbox]").Change(false);

        Assert.Equal("/projects/SHOP/items", Address);
    }

    // AC-40
    [Fact]
    public void An_address_that_is_opened_again_shows_the_same()
    {
        var page = Open($"/items?path=~/functional&type=requirement&q=title&item={_req1}");

        Assert.Equal("functional", page.Find(".paths [aria-current] span").TextContent);
        Assert.Equal("requirement", page.Find("select").GetAttribute("value"));
        Assert.Equal("title", page.Find("[type=search]").GetAttribute("value"));
        Assert.False(page.Find("[type=checkbox]").HasAttribute("checked"));
        Assert.Equal(["REQ-1", "REQ-2"], Texts(page, "tbody code"));
        Assert.Equal("Title of REQ-1", page.Find("tbody [aria-current=true]").TextContent);
        Assert.Equal("Title of REQ-1", page.Find(".details h2").TextContent);
        Assert.Single(JSInterop.Invocations["wreq.showSelected"]);

        // The list must not jump when only its limits change.
        page.Find("select").Change("");
        Assert.Single(JSInterop.Invocations["wreq.showSelected"]);
        Follow(page, "AC-1 Title of AC-1", ".details");
        Assert.Equal(2, JSInterop.Invocations["wreq.showSelected"].Count);
    }

    [Fact]
    public void A_click_selects_and_the_list_stays_as_it_is()
    {
        var page = Open("/items?type=requirement");

        Follow(page, "Title of REQ-1", "tbody");

        Assert.Equal($"/projects/SHOP/items?type=requirement&item={_req1}", Address);
        Assert.Equal(3, page.FindAll("tbody tr").Count);
        Assert.Equal("Title of REQ-1", page.Find(".details h2").TextContent);
    }

    // The project is read once, and what was open on the map is open again.
    [Fact]
    public async Task Another_view_shows_the_same_item_without_reading_anything_again()
    {
        var page = Open($"?item={_req1}");
        page.FindAll(".band").Single(band => band.TextContent.Contains("non-functional", StringComparison.Ordinal)).Click();
        Click(page, "Make the map larger");

        Follow(page, "Items", ".tabs");
        Assert.Equal($"/projects/SHOP/items?item={_req1}", Address);
        Assert.Equal("Title of REQ-1", page.Find("tbody [aria-current=true]").TextContent);
        Assert.Empty(page.FindAll(".map, .size"));

        Follow(page, "Map", ".tabs");
        Assert.Equal(["REQ-1", "REQ-3"], Texts(page, ".box code"));
        Assert.Equal("120 %", page.Find(".size").TextContent);
        await Reader.Received(1).ReadAsync("SHOP", Arg.Any<CancellationToken>());
    }

    [Fact]
    public void An_empty_project_has_an_empty_list()
    {
        var page = OpenProject(new SmallProject(), "/projects/SHOP/items");

        Assert.Equal(["~ 0"], Texts(page, ".paths a"));
        Assert.Equal("This project has no items yet.", page.Find(".listed p").TextContent);
    }

    // AC-39
    [Fact]
    public void The_list_works_for_any_workflow()
    {
        var workflow = new Workflow(
            [SmallProject.Type("risk", "R"), SmallProject.Type("safetyMeasure", "M")], [new("reduces", "safetyMeasure", "risk", SuspectOnChange: true, Required: true)]);
        var page = OpenProject(new SmallProject(workflow).With("~", "R-1", "R-2", "M-1").Link("reduces", "M-1", "R-1"), "/projects/SHOP/items");

        Assert.Equal(["All types", "Risk", "Safety measure"], Texts(page, "option"));
        Assert.Equal(
            ["R-1 Title of R-1 Risk draft 1", "R-2 Title of R-2 No safety measure Risk draft 1", "M-1 Title of M-1 Safety measure draft 1"],
            Texts(page, "tbody tr"));
    }

    private IRenderedComponent<Router> Open(string address) => OpenProject(_project, "/projects/SHOP" + address);
}
