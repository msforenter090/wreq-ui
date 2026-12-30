using System.Net;
using System.Text.Json;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Wreq.Web.Api;
using Wreq.Web.Components;
using static Wreq.Web.Tests.TestData;

namespace Wreq.Web.Tests.Components;

/// <summary>Reviewing suspect links, through the pages and the router, with the API mocked.</summary>
public class ReviewTests : BunitContext
{
    private readonly IWreqApi _api = Substitute.For<IWreqApi>();
    private readonly Item _search = Item("requirement", "Search items", "~/items", ("text", "Sorted by path.")) with { Version = 2, Status = "approved" };
    private readonly Item _speed = Item("requirement", "Fast reads", "~/speed", ("text", "Within 100 ms.")) with { Version = 2 };
    private readonly Item _byPath = Item("acceptanceCriterion", "By path", "~/items");
    private readonly Item _byText = Item("acceptanceCriterion", "By text", "~/items");
    private readonly Item _within = Item("acceptanceCriterion", "Within the limit", "~/speed");
    private readonly Link _pathLink;
    private readonly Link _textLink;
    private readonly Link _speedLink;

    public ReviewTests()
    {
        this.AddSignedInUser();
        Services.AddSingleton(_api);
        _pathLink = Link("verifies", _byPath, _search, suspect: true);
        _textLink = Link("verifies", _byText, _search, suspect: true);
        _speedLink = Link("verifies", _within, _speed, suspect: true);
        _api.GetWorkflowAsync("WREQ", Arg.Any<CancellationToken>()).Returns(Workflow);
        _api.GetItemsAsync("WREQ", Arg.Any<CancellationToken>()).Returns([_search, _speed, _byPath, _byText, _within]);
        Links(_pathLink, _textLink, _speedLink);
        Store(_search, 1, ("title", "Search items"), ("text", "Sorted by title."));
        Store(_speed, 1, ("title", "Fast reads"), ("text", "Within 200 ms."));
    }

    private NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();

    [Fact]
    public async Task Changed_items_are_listed_with_what_changed_and_the_links_to_them()
    {
        var page = Open("/projects/WREQ");
        Assert.Equal("Review (3)", page.Find(".top nav a:last-child").TextContent);

        Navigation.NavigateTo(page.Find(".top nav a:last-child").GetAttribute("href")!);

        Assert.Equal(["Search items", "Fast reads"], page.FindAll(".tree strong").Select(e => e.TextContent));
        Assert.Equal(["Requirement, 2 links", "Requirement, 1 link"], page.FindAll(".tree span").Select(e => e.TextContent));
        Assert.Equal("Search items", page.Find(".reader h1").TextContent);
        Assert.Equal(("title", "path"), (page.Find(".diff del").TextContent, page.Find(".diff ins").TextContent));
        Assert.Equal(["By path", "By text"], page.FindAll(".reader .open").Select(e => e.TextContent));
        Assert.Contains("Verifies this", page.FindAll(".reader h3").Select(e => e.TextContent));
        await _api.Received(1).GetVersionAsync("WREQ", _search.Id, 1, Arg.Any<CancellationToken>());
        await _api.DidNotReceive().GetVersionAsync("WREQ", _speed.Id, 1, Arg.Any<CancellationToken>()); // only when it is looked at
    }

    [Fact]
    public async Task A_link_is_confirmed_at_the_version_on_the_screen()
    {
        var page = Open($"/projects/WREQ/review?item={_search.Id}");
        Links(_textLink, _speedLink);

        Button(page, "Still valid: By path").Click();

        await _api.Received(1).ReviewLinkAsync("WREQ", _pathLink.Id, new LinkReview(2), Arg.Any<CancellationToken>());
        Assert.Equal(["By text"], page.FindAll(".reader .open").Select(e => e.TextContent));
        Assert.Equal("Review (2)", page.Find(".top nav a:last-child").TextContent);
        await _api.Received(1).GetVersionAsync("WREQ", _search.Id, 1, Arg.Any<CancellationToken>()); // not read twice

        Links(_speedLink);
        Button(page, "Still valid: By text").Click();
        Assert.EndsWith($"/review?item={_speed.Id}", Navigation.Uri, StringComparison.Ordinal); // on to the next one
        Assert.Equal(("Fast reads", "Fast reads"), (page.Find(".reader h1").TextContent, page.Find(".panel h2").TextContent));
    }

    [Fact]
    public void After_the_last_link_nothing_is_left_to_review()
    {
        Links(_pathLink);
        var page = Open($"/projects/WREQ/review?item={_search.Id}");
        Links();

        Button(page, "Still valid: By path").Click();

        Assert.Equal("Nothing to review", page.Find(".reader h1").TextContent);
        Assert.Equal("Review", page.Find(".top nav a:last-child").TextContent);
    }

    [Fact]
    public void A_link_to_a_draft_cannot_be_confirmed_until_its_status_is_changed()
    {
        var page = Open($"/projects/WREQ/review?item={_within.Id}");
        Assert.Contains("It has to leave draft before links to it can be confirmed.", page.Find(".notice").TextContent, StringComparison.Ordinal);
        Assert.True(Button(page, "Still valid: Within the limit").HasAttribute("disabled"));

        Button(page, "Show its status").Click();
        Assert.Equal("Fast reads", page.Find(".panel h2").TextContent);
        Assert.Empty(page.FindAll(".notice button"));

        var approved = _speed with { Status = "approved", Revision = 2 };
        _api.SetStatusAsync("WREQ", _speed.Id, Arg.Any<StatusChange>(), Arg.Any<CancellationToken>()).Returns(approved);
        _api.GetItemsAsync("WREQ", Arg.Any<CancellationToken>()).Returns([_search, approved, _byPath, _byText, _within]);
        page.Find("#status").Change("approved");

        Assert.Empty(page.FindAll(".notice"));
        Assert.False(Button(page, "Still valid: Within the limit").HasAttribute("disabled"));
    }

    [Fact]
    public void A_change_made_in_the_meantime_is_shown_and_not_confirmed()
    {
        var page = Open($"/projects/WREQ/review?item={_search.Id}");
        _api.ReviewLinkAsync("WREQ", _pathLink.Id, Arg.Any<LinkReview>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new WreqApiException("The review is of version 2.", HttpStatusCode.Conflict) { Code = "link.staleReview" });
        var changed = _search with { Version = 3, Fields = Item("requirement", "Search items", "~/items", ("text", "Sorted by status.")).Fields };
        _api.GetItemsAsync("WREQ", Arg.Any<CancellationToken>()).Returns([changed, _speed, _byPath, _byText, _within]);

        Button(page, "Still valid: By path").Click();

        Assert.StartsWith("Not confirmed: this was changed elsewhere", page.Find(".reader [role=alert]").TextContent, StringComparison.Ordinal);
        Assert.Equal("status", page.Find(".diff ins").TextContent);
        Assert.Equal(2, page.FindAll(".reader .open").Count);
    }

    [Fact]
    public void The_item_that_links_can_be_read_and_edited_beside_the_change()
    {
        var page = Open($"/projects/WREQ/review?item={_search.Id}");

        page.FindAll(".reader .open")[1].Click();
        Assert.Equal(("Search items", "By text"), (page.Find(".reader h1").TextContent, page.Find(".panel h2").TextContent));

        Button(page, "Edit By path").Click();
        Assert.Equal(("Search items", "By path"), (page.Find(".reader h1").TextContent, page.Find("#field-title").GetAttribute("value")));
        Assert.True(Button(page, "Edit By text").HasAttribute("disabled")); // one form at a time

        var saved = _byPath with { Revision = 2 };
        _api.UpdateItemAsync("WREQ", _byPath.Id, Arg.Any<ItemChange>(), Arg.Any<CancellationToken>()).Returns(saved);
        page.Find("#field-title").Input("By folder");
        page.Find(".editing .primary").Click();

        Assert.Empty(page.FindAll(".editing"));
        Assert.Equal("Search items", page.Find(".reader h1").TextContent);
        Assert.Equal(2, page.FindAll(".reader .open").Count); // editing alone confirms nothing
    }

    [Fact]
    public void Links_reviewed_at_different_versions_show_the_changes_since_each()
    {
        var latest = _search with { Version = 3 };
        _api.GetItemsAsync("WREQ", Arg.Any<CancellationToken>()).Returns([latest, _byPath, _byText]);
        Links(_pathLink, _textLink with { ReviewedVersion = 2 });
        Store(_search, 2, ("title", "Search items"), ("text", "Sorted by status."));

        var page = Open($"/projects/WREQ/review?item={_search.Id}");

        Assert.Equal(["Changes since version 1", "Does this still fit?", "Changes since version 2", "Does this still fit?"], page.FindAll(".reader h2").Select(e => e.TextContent));
        Assert.Equal(["title", "status"], page.FindAll(".diff del").Select(e => e.TextContent));
    }

    [Fact]
    public void The_details_of_an_item_lead_to_the_review_of_its_suspect_links()
    {
        var page = Open($"/projects/WREQ/items?item={_within.Id}");

        Navigation.NavigateTo(page.Find(".panel .review").GetAttribute("href")!);

        Assert.EndsWith($"/review?item={_speed.Id}", Navigation.Uri, StringComparison.Ordinal);
        Assert.Equal("Fast reads", page.Find(".reader h1").TextContent);
        Assert.Empty(page.FindAll(".panel .review"));
    }

    [Fact]
    public void Without_the_old_version_nothing_can_be_confirmed()
    {
        _api.GetVersionAsync("WREQ", _search.Id, 1, Arg.Any<CancellationToken>()).ThrowsAsync(new WreqApiException("Cannot reach the wreq API."));
        var page = Open($"/projects/WREQ/review?item={_search.Id}");
        Assert.True(Button(page, "Still valid: By path").HasAttribute("disabled"));

        Store(_search, 1, ("title", "Search items"), ("text", "Sorted by title."));
        Button(page, "Try again").Click();
        Assert.False(Button(page, "Still valid: By path").HasAttribute("disabled"));
    }

    private void Links(params Link[] links) => _api.GetLinksAsync("WREQ", Arg.Any<CancellationToken>()).Returns(links);

    private void Store(Item item, int version, params (string Name, object Value)[] fields) => _api.GetVersionAsync("WREQ", item.Id, version, Arg.Any<CancellationToken>())
        .Returns(new ItemVersion(version, "approved", fields.ToDictionary(f => f.Name, f => JsonSerializer.SerializeToElement(f.Value))));

    private static IElement Button(IRenderedComponent<Routes> page, string name) =>
        page.FindAll("button").Single(b => (b.GetAttribute("aria-label") ?? b.TextContent.Trim()) == name);

    private IRenderedComponent<Routes> Open(string address)
    {
        Navigation.NavigateTo(address);
        return Render<Routes>();
    }
}
