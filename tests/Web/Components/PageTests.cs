using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Wreq.Web.Api;
using Wreq.Web.Components;
using Wreq.Web.Components.Pages;
using Wreq.Web.Components.Shared;
using static Wreq.Web.Tests.TestData;

namespace Wreq.Web.Tests.Components;

public class PageTests : BunitContext
{
    private readonly IWreqApi _api = Substitute.For<IWreqApi>();
    private readonly Item _requirement = Item("requirement", "Search items", "~/done/items", ("text", "Find items by **kind**."));
    private readonly Item _uncovered = Item("requirement", "Fast reads", "~/planned");
    private readonly Item _criterion = Item("acceptanceCriterion", "By path", "~/done/items", ("then", "It is found"));

    public PageTests()
    {
        this.AddSignedInUser();
        Services.AddSingleton(_api);
        _api.GetProjectsAsync(Arg.Any<CancellationToken>())
            .Returns([new Project("WREQ", "wreq", new WorkflowReference("default", 1), DateTime.UnixEpoch)]);
        _api.GetWorkflowAsync("WREQ", Arg.Any<CancellationToken>()).Returns(Workflow);
        _api.GetItemsAsync("WREQ", Arg.Any<CancellationToken>()).Returns([_requirement, _uncovered, _criterion]);
        _api.GetLinksAsync("WREQ", Arg.Any<CancellationToken>()).Returns([Link("verifies", _criterion, _requirement, suspect: true)]);
    }

    // A document, with headings in its text.
    private readonly Item _plan = Item("testPlan", "Test plan", "~/docs", ("content", "# Goals\n\nFind faults.\n\n## Status\n\n<b>Early</b>"));

    private NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();

    [Fact]
    public async Task Projects_link_to_their_map()
    {
        var page = Render<Projects>();

        Assert.Equal("/projects/WREQ", page.Find(".projects a").GetAttribute("href"));
        await _api.Received(1).GetProjectsAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/projects/WREQ")]
    [InlineData("/not-found")]
    public void Every_page_can_switch_between_light_and_dark(string address)
    {
        Assert.Single(Open(address).FindAll(".top button[data-toggle-theme]"));
    }

    [Fact]
    public void A_failed_request_can_be_tried_again()
    {
        _api.GetProjectsAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new WreqApiException("Cannot reach the wreq API."));
        var page = Render<Projects>();
        Assert.Contains("Cannot reach the wreq API.", page.Find("[role=alert]").TextContent, StringComparison.Ordinal);

        _api.GetProjectsAsync(Arg.Any<CancellationToken>()).Returns([]);
        page.Find("[role=alert] button").Click();

        Assert.Contains("There are no projects yet", page.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_project_opens_on_the_map_with_closed_paths_and_reads_the_api_once()
    {
        var page = Open("/projects/WREQ");

        Assert.Equal(["~/done/items", "~/planned"], page.FindAll(".path .title").Select(e => e.TextContent));
        Assert.Empty(page.FindAll(".sheet .item"));
        await _api.Received(1).GetWorkflowAsync("WREQ", Arg.Any<CancellationToken>());
        await _api.Received(1).GetItemsAsync("WREQ", Arg.Any<CancellationToken>());
        await _api.Received(1).GetLinksAsync("WREQ", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Clicking_an_item_opens_it_and_puts_it_in_the_address()
    {
        var page = Open("/projects/WREQ");
        page.Find(".path").Click();
        page.Find(".sheet .item").Click();
        Assert.EndsWith($"?item={_requirement.Id}", Navigation.Uri, StringComparison.Ordinal);

        Assert.Equal(["Search items", "By path"], page.FindAll(".sheet .item .title").Select(e => e.TextContent));
        Assert.Equal("Search items", page.Find(".panel h2").TextContent);
        Assert.Equal("Find items by <strong>kind</strong>.", page.Find(".panel .markdown p").InnerHtml);
        Assert.Contains("reviewed at version 1, now 2", page.Find(".panel .links").TextContent, StringComparison.Ordinal);

        page.Find(".sheet .item.selected").Click();
        Assert.Single(page.FindAll(".sheet .item"));
        await _api.Received(1).GetItemsAsync("WREQ", Arg.Any<CancellationToken>()); // clicks do not ask the API again
    }

    [Fact]
    public void An_address_with_a_criterion_opens_the_map_around_it()
    {
        var page = Open($"/projects/WREQ?item={_criterion.Id}");

        Assert.Equal("By path", page.Find(".sheet .item.selected .title").TextContent);
    }

    [Fact]
    public void The_item_list_is_filtered_by_path_and_by_missing_criteria()
    {
        var page = Open("/projects/WREQ/items?path=~/planned");
        Assert.Equal(["Fast reads"], page.FindAll(".row strong").Select(e => e.TextContent));
        Assert.Equal(["~3", "done2", "items2", "planned1"], page.FindAll(".tree button").Select(e => e.TextContent.Trim()));

        page = Open("/projects/WREQ/items");
        Assert.Equal(3, page.FindAll(".row").Count);
        page.Find("#uncovered").Change(true);
        Assert.Equal(["Fast reads"], page.FindAll(".row strong").Select(e => e.TextContent));
    }

    [Fact]
    public void Search_applies_while_typing_and_is_kept_in_the_address()
    {
        var page = Open("/projects/WREQ/items");

        page.Find("#search").Input("KIND");
        Assert.Equal(["Search items"], page.FindAll(".row strong").Select(e => e.TextContent));

        page.Find("#search").Change("KIND");
        Assert.EndsWith("?q=KIND", Navigation.Uri, StringComparison.Ordinal);
    }

    [Fact]
    public void The_views_switch_and_keep_the_selected_item()
    {
        var page = Open($"/projects/WREQ?item={_criterion.Id}");

        Navigation.NavigateTo(page.FindAll(".top nav a")[1].GetAttribute("href")!);
        Assert.Empty(page.FindAll(".sheet"));
        Assert.Equal("By path", page.Find(".row[aria-pressed=true] strong").TextContent);

        Navigation.NavigateTo(page.FindAll(".top nav a")[0].GetAttribute("href")!);
        Assert.Equal("By path", page.Find(".sheet .item.selected .title").TextContent);
    }

    [Fact]
    public async Task The_3d_view_shares_the_selected_item_with_the_other_views()
    {
        var module = JSInterop.SetupModule("./Components/Shared/GraphView.razor.js");
        module.Mode = JSRuntimeMode.Loose;
        module.SetupModule("create", _ => true).Mode = JSRuntimeMode.Loose;
        var page = Open("/projects/WREQ/3d");
        Assert.Equal("3D", page.Find("nav [aria-current=page]").TextContent);

        await page.FindComponent<GraphView>().Instance.SelectAsync(_criterion.Id);

        Assert.EndsWith($"/3d?item={_criterion.Id}", Navigation.Uri, StringComparison.Ordinal);
        Assert.Equal("By path", page.Find(".panel h2").TextContent);
        Assert.Equal($"/projects/WREQ?item={_criterion.Id}", page.Find("nav a").GetAttribute("href"));
        await _api.Received(1).GetItemsAsync("WREQ", Arg.Any<CancellationToken>());

        page.Find(".tools .link").Click();
        Assert.EndsWith("/projects/WREQ/3d", Navigation.Uri, StringComparison.Ordinal);
    }

    [Fact]
    public void A_source_in_another_path_can_be_followed_from_the_map()
    {
        _api.GetLinksAsync("WREQ", Arg.Any<CancellationToken>()).Returns(
            [Link("verifies", _criterion, _requirement), Link("derivesFrom", _uncovered, _requirement, suspect: true)]);
        var page = Open($"/projects/WREQ?item={_uncovered.Id}");
        Assert.Equal("Derived from", page.Find(".panel .links h3").TextContent);
        Assert.Equal("suspect", page.Find(".sheet .item.selected .tag").TextContent);

        var source = page.Find(".sheet .source");
        Assert.Equal("derives from: Search items", source.TextContent.Trim());
        source.Click();

        Assert.Equal("Search items", page.Find(".sheet .item.selected .title").TextContent);
        Assert.Equal(["Verifies this", "Derived requirements"], page.FindAll(".panel .links h3").Select(e => e.TextContent));
        JSInterop.VerifyFocusAsyncInvoke(calledTimes: 2); // the map moves to each selected item
    }

    [Fact]
    public void The_map_explains_indented_items()
    {
        var derived = Item("requirement", "Search by path", "~/done/items");
        _api.GetItemsAsync("WREQ", Arg.Any<CancellationToken>()).Returns([_requirement, derived]);
        _api.GetLinksAsync("WREQ", Arg.Any<CancellationToken>()).Returns([Link("derivesFrom", derived, _requirement)]);
        var page = Open("/projects/WREQ");
        Assert.DoesNotContain("indented", page.Find(".map .tools").TextContent, StringComparison.Ordinal);

        page.Find(".path").Click();

        Assert.Contains("An indented item derives from the one above it.", page.Find(".map .tools").TextContent, StringComparison.Ordinal);
        Assert.Equal("Search by path (derives from: Search items)", page.FindAll(".sheet .item .title")[1].GetAttribute("title"));
    }

    [Fact]
    public void A_branch_closes_and_opens_with_its_own_button_without_selecting_the_item()
    {
        var derived = Item("requirement", "Search by path", "~/done/items");
        _api.GetItemsAsync("WREQ", Arg.Any<CancellationToken>()).Returns([_requirement, derived, _criterion]);
        _api.GetLinksAsync("WREQ", Arg.Any<CancellationToken>()).Returns(
            [Link("derivesFrom", derived, _requirement, suspect: true), Link("verifies", _criterion, _requirement)]);
        var page = Open("/projects/WREQ");
        page.Find(".path").Click();
        Assert.Single(page.FindAll(".tree-line"));
        Assert.Equal("true", page.Find(".toggle").GetAttribute("aria-expanded"));

        page.Find(".toggle").Click();

        Assert.Equal(["Search items"], page.FindAll(".sheet .item .title").Select(e => e.TextContent));
        Assert.Equal(["1 linked", "1 derived, 1 suspect"], page.FindAll(".sheet .note span").Select(e => e.TextContent));
        Assert.Empty(page.FindAll(".tree-line"));
        Assert.EndsWith("/projects/WREQ", Navigation.Uri, StringComparison.Ordinal);

        page.Find(".sheet .item").Click();
        var note = page.Find(".sheet .note span"); // shorter, because the criterion is open beside it
        Assert.Equal(("1 suspect", "Hidden in the closed branch: 1 derived, 1 suspect"), (note.TextContent, note.GetAttribute("title")));

        page.Find(".toggle").Click();
        Assert.Equal(["Search items", "By path", "Search by path"], page.FindAll(".sheet .item .title").Select(e => e.TextContent));
    }

    // Through the router, so that navigation inside the page behaves as in the browser.
    [Fact]
    public void A_document_is_read_in_place_of_the_view_with_its_details_beside_it()
    {
        Store(_plan);
        var page = Open($"/projects/WREQ/items?path=~/docs&item={_plan.Id}");
        Assert.Contains("Find faults.", page.Find(".panel .markdown").TextContent, StringComparison.Ordinal);

        Follow(page, ".panel .read");

        Assert.StartsWith("http://localhost/projects/WREQ/read?", Navigation.Uri, StringComparison.Ordinal);
        Assert.Empty(page.FindAll(".row"));
        Assert.Equal("Test plan", page.Find(".reader h1").TextContent);
        Assert.Contains("&lt;b&gt;Early&lt;/b&gt;", page.Find(".reader .markdown").InnerHtml, StringComparison.Ordinal);
        Assert.NotEmpty(page.FindAll(".panel #status"));
        Assert.Empty(page.FindAll(".panel .markdown, .panel .read")); // the text is not there twice

        Follow(page, ".reader .close");

        Assert.Equal($"http://localhost/projects/WREQ/items?path=~/docs&item={_plan.Id}", Navigation.Uri);
        Assert.Single(page.FindAll(".row"));
    }

    [Fact]
    public void The_contents_of_a_document_lead_to_its_headings()
    {
        Store(_plan);
        var page = Open($"/projects/WREQ/read?item={_plan.Id}");

        var links = page.FindAll(".contents a");
        Assert.Equal(["Goals", "Status"], links.Select(l => l.TextContent));
        Assert.All(links, link =>
        {
            var parts = link.GetAttribute("href")!.Split('#');
            Assert.Equal(Navigation.Uri, parts[0]); // not only "#id", which would lead to the start page
            Assert.Equal(link.TextContent, page.Find($"#{parts[1]}").TextContent);
        });
        Assert.EndsWith("/projects/WREQ?item=" + _plan.Id, page.Find(".reader .close").GetAttribute("href"), StringComparison.Ordinal);
    }

    [Fact]
    public void An_item_with_several_texts_shows_each_under_the_name_of_its_field()
    {
        var workflow = Workflow with
        {
            Definition = Workflow.Definition with
            {
                ItemTypes = [Type("decision", "ADR", Field("title", "string", true), Field("context", "markdown"), Field("decision", "markdown"), Field("consequences", "markdown"))],
                LinkTypes = [],
            },
        };
        _api.GetWorkflowAsync("WREQ", Arg.Any<CancellationToken>()).Returns(workflow);
        var decision = Item("decision", "Use Blazor", "~/a", ("context", "## Before\n\nNothing"), ("decision", "Blazor"));
        Store(decision);

        var page = Open($"/projects/WREQ/read?item={decision.Id}");

        Assert.Equal(["Context", "Decision"], page.FindAll(".reader article > h2").Select(h => h.TextContent)); // the empty one is left out
        Assert.Equal(["Context", "Before", "Decision"], page.FindAll(".contents a").Select(l => l.TextContent));
    }

    [Fact]
    public void The_reading_view_keeps_working_when_something_else_is_selected()
    {
        Store(_requirement, _uncovered, _criterion);
        var page = Open($"/projects/WREQ/read?item={_requirement.Id}#part-1-2");
        page.Find(".panel .linked .open").Click();
        Assert.EndsWith($"/read?item={_criterion.Id}", Navigation.Uri, StringComparison.Ordinal); // without the heading of the other one
        Assert.Equal("By path", page.Find(".reader h1").TextContent);

        Navigation.NavigateTo($"/projects/WREQ/read?item={_uncovered.Id}");
        Assert.Contains("no longer texts", page.Find(".reader").TextContent, StringComparison.Ordinal);
        Navigation.NavigateTo("/projects/WREQ/read");
        Assert.Contains("Select an item", page.Find(".reader").TextContent, StringComparison.Ordinal);

        Assert.Empty(Open($"/projects/WREQ?item={_uncovered.Id}").FindAll(".panel .read")); // nothing to read
    }

    [Fact]
    public void Searching_while_reading_leads_to_the_list()
    {
        Store(_plan, _requirement);
        var page = Open($"/projects/WREQ/read?item={_plan.Id}");

        page.Find("#search").Input("kind");
        page.Find("#search").Change("kind");

        Assert.Equal($"http://localhost/projects/WREQ/items?item={_plan.Id}&q=kind", Navigation.Uri);
        Assert.Equal(["Search items"], page.FindAll(".row strong").Select(e => e.TextContent));
    }

    private void Store(params Item[] items)
    {
        _api.GetItemsAsync("WREQ", Arg.Any<CancellationToken>()).Returns(items);
    }

    // What the browser does when a link is clicked.
    private void Follow(IRenderedComponent<Routes> page, string link) => Navigation.NavigateTo(page.Find(link).GetAttribute("href")!);

    private IRenderedComponent<Routes> Open(string address)
    {
        Navigation.NavigateTo(address);
        return Render<Routes>();
    }
}
