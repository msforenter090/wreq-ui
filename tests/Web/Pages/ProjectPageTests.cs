using AngleSharp.Dom;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Wreq.Web.Api;
using Wreq.Web.Components.Pages;

namespace Wreq.Web.Tests.Pages;

public sealed class ProjectPageTests : PageTest
{
    private readonly SmallProject _project = new SmallProject()
        .With("~/a", "REQ-1", "REQ-2", "REQ-3", "AC-1", "AC-2").With("~/b", "REQ-4")
        .Link("verifies", "AC-1", "REQ-1", suspect: true).Link("verifies", "AC-2", "REQ-1")
        .Link("derivesFrom", "REQ-2", "REQ-1").Link("derivesFrom", "REQ-3", "REQ-4", suspect: true);

    // AC-1, AC-3
    [Fact]
    public void A_project_opens_on_its_map_with_everything_closed()
    {
        var page = Open();

        Assert.Equal(["Requirement", "Acceptance criterion", "Screen", "Behavioral test"], Texts(page, ".type .title"));
        Assert.Equal(["4 REQ, derived from each other", "2 AC", "0 SCR", "0 BT"], Texts(page, ".type .facts"));
        Assert.Equal(["Implements", "Tests ★", "Verifies ★"], Texts(page, "svg text").Order());
        Assert.Equal(
            "Acceptance criterion verifies requirement, Behavioral test tests acceptance criterion, Screen implements requirement",
            page.Find("svg").GetAttribute("aria-label"));
        Assert.Equal(["Decision 0"], Texts(page, ".apart button"));
        Assert.Equal(["~/a", "~/b"], page.FindAll(".band .name").Select(name => name.TextContent));
        Assert.Equal(["3 REQ, 2 AC", "1 REQ"], Texts(page, ".band .count"));
        Assert.Equal("2 suspect", Text(Assert.Single(page.FindAll(".band .suspect"))));
        Assert.Empty(page.FindAll(".box, .details"));
        Assert.Equal("Map", page.Find("[aria-current=page]").TextContent);
    }

    // AC-58
    [Fact]
    public void A_new_project_has_an_empty_map()
    {
        var page = Open(new SmallProject());

        Assert.Equal(4, page.FindAll(".type").Count);
        Assert.Equal("This project has no items yet.", page.Find(".empty").TextContent);
    }

    // AC-4
    [Fact]
    public void The_first_click_selects_and_opens_and_the_second_one_closes()
    {
        var page = Open();
        Band(page, "~/a").Click();
        Assert.Equal("REQ-1 draft 2 AC, suspect › Title of REQ-1", Text(Box(page, "REQ-1")));
        Assert.Equal(("false", "false"), (Box(page, "REQ-1").GetAttribute("aria-expanded"), Box(page, "REQ-1").GetAttribute("aria-pressed")));

        Box(page, "REQ-1").Click();

        Assert.Equal($"/projects/SHOP?item={SmallProject.IdOf("REQ-1")}", Address);
        Assert.Equal(["AC-1 draft suspect Title of AC-1", "AC-2 draft Title of AC-2"], Texts(page, ".arm .box"));
        Assert.Single(page.FindAll(".arm.suspect-line"));
        Assert.Equal("Title of REQ-1", page.Find(".details h2").TextContent);
        Assert.Equal(("true", "true"), (Box(page, "REQ-1").GetAttribute("aria-expanded"), Box(page, "REQ-1").GetAttribute("aria-pressed")));

        Box(page, "REQ-1").Click();

        Assert.Empty(page.FindAll(".arm"));
        Assert.Equal(("false", "true"), (Box(page, "REQ-1").GetAttribute("aria-expanded"), Box(page, "REQ-1").GetAttribute("aria-pressed")));
        Assert.Equal("Title of REQ-1", page.Find(".details h2").TextContent);

        // The user knows where the item is, and the map must not move under the pointer.
        Assert.Empty(JSInterop.Invocations["wreq.showSelected"]);
    }

    [Fact]
    public void An_open_item_that_is_not_selected_stays_open_when_it_is_clicked()
    {
        var page = Open();
        Band(page, "~/a").Click();
        Box(page, "REQ-1").Click();
        Box(page, "AC-2").Click();
        Assert.Null(Box(page, "AC-2").GetAttribute("aria-expanded"));

        Box(page, "REQ-1").Click();

        Assert.Equal(2, page.FindAll(".arm").Count);
        Assert.Equal("Title of REQ-1", page.Find("[aria-pressed=true] .title").TextContent);
    }

    // AC-5
    [Fact]
    public void An_item_in_the_address_can_be_seen_and_is_marked()
    {
        var page = Open(item: SmallProject.IdOf("AC-1").ToString());

        Assert.Equal("AC-1 draft suspect Title of AC-1", Text(page.Find("[aria-pressed=true]")));
        Assert.Equal(["true", "false"], page.FindAll(".band").Select(band => band.GetAttribute("aria-expanded")));
        Assert.Equal("Title of AC-1", page.Find(".details h2").TextContent);
        Assert.Single(JSInterop.Invocations["wreq.showSelected"]);
    }

    [Theory]
    [InlineData("nothing")]
    [InlineData("00000000-0000-0000-0000-000000000001")]
    public void An_unknown_item_in_the_address_is_explained(string item)
    {
        var page = Open(item: item);

        Assert.Equal("This project has no item with the id in the address. It may have been removed.", page.Find(".details p").TextContent);
        Assert.Equal(2, page.FindAll(".band").Count);

        Click(page, "Close the details");

        Assert.Equal("/projects/SHOP", Address);
        Assert.Empty(page.FindAll(".details"));
    }

    // AC-15, AC-21, and the back button (REQ-29)
    [Fact]
    public void Links_lead_to_the_other_item_in_both_directions()
    {
        var page = Open(item: SmallProject.IdOf("REQ-1").ToString());
        Assert.Equal(["Verifies this", "Derived from this"], Texts(page, ".details h3"));
        Assert.Equal(["AC-1 Title of AC-1 suspect: reviewed at version 1, now 2 Review", "AC-2 Title of AC-2", "REQ-2 Title of REQ-2"], Texts(page, ".details li"));

        Follow(page, "AC-1 Title of AC-1");
        Assert.Equal("Title of AC-1", page.Find(".details h2").TextContent);
        Assert.Equal("Title of AC-1", page.Find("[aria-pressed=true] .title").TextContent);
        Assert.Equal(["Verifies"], Texts(page, ".details h3"));
        Assert.Equal(["REQ-1 Title of REQ-1 suspect: reviewed at version 1, now 2 Review"], Texts(page, ".details li"));

        Follow(page, "REQ-1 Title of REQ-1");
        Assert.Equal("Title of REQ-1", page.Find(".details h2").TextContent);
        Assert.Equal(3, JSInterop.Invocations["wreq.showSelected"].Count);

        Click(page, "Close the details");
        Assert.Equal("/projects/SHOP", Address);
        Assert.Empty(page.FindAll(".details, [aria-pressed=true]"));
    }

    // AC-14
    [Fact]
    public void An_item_that_nothing_links_to_says_what_is_missing()
    {
        var page = Open(item: SmallProject.IdOf("REQ-2").ToString());

        Assert.Equal(["No acceptance criterion or screen", "No acceptance criterion or screen"], Texts(page, ".box .missing"));
        Assert.DoesNotContain("No acceptance", Text(Box(page, "REQ-1")));
        Assert.Equal("No acceptance criterion or screen", page.Find(".details .missing").TextContent);
    }

    // AC-12, AC-13, AC-74
    [Fact]
    public async Task A_search_opens_the_way_to_each_match_and_closes_it_again()
    {
        var page = Open();
        Band(page, "~/b").Click();

        await SearchAsync(page, "TITLE ac-1");

        Assert.Equal($"/projects/SHOP?q=TITLE%20ac-1", Address);
        Assert.Equal(["REQ-1", "AC-1"], Texts(page, ".box code"));
        Assert.Equal(["true", "false"], page.FindAll(".box").Select(box => box.ClassList.Contains("on-the-way") ? "true" : "false"));
        Assert.Equal(["~/a"], page.FindAll(".band .name").Select(name => name.TextContent));
        Assert.Equal("1 found", page.Find(".search [role=status]").TextContent);

        Box(page, "AC-1").Click();
        await SearchAsync(page, "nothing like it");

        Assert.Equal("No item has these words.", page.Find(".empty").TextContent);
        Assert.Equal("0 found", page.Find(".search [role=status]").TextContent);
        Assert.Equal("Title of AC-1", page.Find(".details h2").TextContent);

        // Then the map is as it was before, and also shows what was selected.
        await SearchAsync(page, "");
        Assert.Equal($"/projects/SHOP?item={SmallProject.IdOf("AC-1")}", Address);
        Assert.Equal(["REQ-1", "AC-1", "AC-2", "REQ-2", "REQ-3", "REQ-4"], Texts(page, ".box code"));
        Assert.Equal("AC-1", page.Find("[aria-pressed=true] code").TextContent);
        Assert.Equal("", page.Find(".search [role=status]").TextContent);
    }

    // The history of the browser has no place for every letter.
    [Fact]
    public async Task Nothing_is_searched_while_the_next_letter_is_typed()
    {
        var page = Open();
        var addresses = new List<string>();
        Services.GetRequiredService<NavigationManager>().LocationChanged += (_, _) => addresses.Add(Address);

        page.Find("[type=search]").Input("a");
        Time.Advance(TimeSpan.FromMilliseconds(150));
        page.Find("[type=search]").Input("ac");
        await WaitAsync(page, 150);
        Assert.Empty(addresses);

        await WaitAsync(page, 50);
        Assert.Equal(["/projects/SHOP?q=ac"], addresses);
        Assert.True(((BunitNavigationManager)Services.GetRequiredService<NavigationManager>()).History.First().Options.ReplaceHistoryEntry);

        // Spaces are no words, so there is nothing to search for any more.
        page.Find("[type=search]").Input("  ");
        await WaitAsync(page, 200);
        Assert.Equal("/projects/SHOP", addresses[^1]);
    }

    // AC-40, and the back button (REQ-29)
    [Fact]
    public void The_words_in_the_address_are_in_the_box()
    {
        var page = Open(query: "?q=ac-2");
        Assert.Equal("ac-2", page.Find("[type=search]").GetAttribute("value"));
        Assert.Equal(["REQ-1", "AC-2"], Texts(page, ".box code"));

        Go("/projects/SHOP");

        Assert.Equal("", page.Find("[type=search]").GetAttribute("value"));
        Assert.Empty(page.FindAll(".box"));
    }

    // AC-7
    [Fact]
    public void A_branch_is_closed_without_selecting_anything()
    {
        var page = Open(item: SmallProject.IdOf("REQ-2").ToString());
        Assert.Equal("− 1 derived", Text(page.Find(".branch")));
        Assert.Equal("true", page.Find(".branch").GetAttribute("aria-expanded"));

        page.Find(".branch").Click();

        Assert.Equal("+ 1 derived", Text(page.Find(".branch")));
        Assert.Empty(page.FindAll(".tree, [aria-pressed=true]"));
        Assert.Equal("Title of REQ-2", page.Find(".details h2").TextContent);
        Assert.EndsWith(SmallProject.IdOf("REQ-2").ToString(), Address);
    }

    // AC-8
    [Fact]
    public void A_label_leads_to_the_source_in_another_path()
    {
        var page = Open();
        Band(page, "~/a").Click();
        var label = page.Find(".label");
        Assert.Equal("Derived from REQ-4 Title of REQ-4, suspect", Text(label));
        Assert.Contains("suspect", label.ClassList);

        label.Click();
        Assert.Equal("Title of REQ-4", page.Find("[aria-pressed=true] .title").TextContent);
        Assert.Equal("Title of REQ-4", page.Find(".details h2").TextContent);

        // Also when it is selected already, but its path was closed.
        Band(page, "~/b").Click();
        Assert.Empty(page.FindAll("[aria-pressed=true]"));
        page.Find(".label").Click();
        Assert.Equal("Title of REQ-4", page.Find("[aria-pressed=true] .title").TextContent);
        Assert.Equal(2, JSInterop.Invocations["wreq.showSelected"].Count);
    }

    [Fact]
    public void An_item_type_opens_its_items_and_everything_can_be_closed()
    {
        var page = Open();

        page.FindAll(".type")[1].Click();
        Assert.Equal(["AC-1", "AC-2"], Texts(page, ".arm code"));

        Click(page, "Collapse all");
        Assert.Empty(page.FindAll(".box"));
    }

    // AC-10
    [Fact]
    public void The_map_can_be_made_smaller_until_40_percent()
    {
        var page = Open();
        Assert.Equal("100 %", page.Find(".size").TextContent);

        Click(page, "Make the map smaller");
        Click(page, "Make the map smaller");
        Click(page, "Make the map smaller");

        Assert.Equal("40 %", page.Find(".size").TextContent);
        Assert.Contains("zoom: 40%", page.Find(".canvas").GetAttribute("style"));
        Assert.True(page.Find("[aria-label='Make the map smaller']").HasAttribute("disabled"));
        Assert.False(page.Find("[aria-label='Make the map larger']").HasAttribute("disabled"));
    }

    // AC-42
    [Fact]
    public async Task When_the_API_does_not_answer_it_can_be_tried_again()
    {
        Reader.ReadAsync("SHOP", Arg.Any<CancellationToken>()).Returns(NoAnswer);
        var page = Render<ProjectPage>(parameters => parameters.Add(p => p.Key, "SHOP"));
        Assert.Contains(NoAnswer.Message, page.Find("[role=alert]").TextContent);

        Reader.ReadAsync("SHOP", Arg.Any<CancellationToken>()).Returns(_project.Read());
        await page.Find("[role=alert] button").ClickAsync();

        Assert.Equal(2, page.FindAll(".band").Count);
        await Reader.Received(2).ReadAsync("SHOP", Arg.Any<CancellationToken>());
    }

    [Fact]
    public void A_project_that_does_not_exist_is_not_tried_again()
    {
        Reader.ReadAsync("NONE", Arg.Any<CancellationToken>()).Returns(new ApiError(ApiErrorKind.NotFound, "Project 'NONE' does not exist."));

        var page = Render<ProjectPage>(parameters => parameters.Add(p => p.Key, "NONE"));

        Assert.Contains("Project 'NONE' does not exist.", page.Find("[role=alert]").TextContent);
        Assert.Empty(page.FindAll("button"));
    }

    [Fact]
    public async Task A_view_that_does_not_exist_is_no_page()
    {
        var isUnknown = false;
        Services.GetRequiredService<NavigationManager>().OnNotFound += (_, _) => isUnknown = true;

        OpenProject(_project, "/projects/SHOP/nothing");

        Assert.True(isUnknown);
        await Reader.DidNotReceiveWithAnyArgs().ReadAsync(default!, default);
    }

    private IRenderedComponent<Router> Open(SmallProject? project = null, string? item = null, string? query = null) =>
        OpenProject(project ?? _project, "/projects/SHOP" + (item is null ? query : $"?item={item}"));

    private static IElement Band(IRenderedComponent<Router> page, string path) =>
        page.FindAll(".band").Single(band => band.QuerySelector(".name")!.TextContent == path);

    private static IElement Box(IRenderedComponent<Router> page, string number) =>
        page.FindAll(".box").Single(box => box.QuerySelector("code")!.TextContent == number);
}
