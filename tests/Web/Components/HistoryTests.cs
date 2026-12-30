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

/// <summary>The versions of an item, through the pages and the router, with the API mocked.</summary>
public class HistoryTests : BunitContext
{
    private readonly IWreqApi _api = Substitute.For<IWreqApi>();
    private readonly Item _requirement = Item("requirement", "Search items", "~/items") with { Version = 3, Revision = 7 };
    private readonly Item _other = Item("requirement", "Fast reads", "~/speed");

    public HistoryTests()
    {
        this.AddSignedInUser();
        Services.AddSingleton(_api);
        _api.GetWorkflowAsync("WREQ", Arg.Any<CancellationToken>()).Returns(Workflow);
        _api.GetLinksAsync("WREQ", Arg.Any<CancellationToken>()).Returns([]);
        _api.GetItemsAsync("WREQ", Arg.Any<CancellationToken>()).Returns([_requirement, _other]);
        Versions(_requirement, "approved", "approved", "draft");
        Versions(_other, "draft");
        Store(_requirement, 1, ("title", "Find items"), ("kind", "functional"), ("text", "The list is **sorted** by title."));
        Store(_requirement, 2, ("title", "Search items"), ("kind", "functional"), ("text", "The list is **sorted** by path."));
        Store(_requirement, 3, ("title", "Search items"), ("kind", "constraint"), ("text", "The list is **sorted** by path."), ("estimate", 5));
        Store(_other, 1, ("title", "Fast reads"), ("text", "Within 200 ms"));
    }

    private NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();

    [Fact]
    public async Task It_opens_with_the_last_change_and_only_reads_the_versions_it_needs()
    {
        var page = Open($"/projects/WREQ/items?path=~/items&item={_requirement.Id}");
        Follow(page, ".panel .history");

        Assert.Equal(["Version 3", "Version 2", "Version 1"], page.FindAll(".tree strong").Select(e => e.TextContent));
        Assert.Contains("draft, 2026-12-03 10:30 UTC", page.Find(".tree button").TextContent, StringComparison.Ordinal);
        Assert.Contains("Ana Author", page.Find(".tree button").TextContent, StringComparison.Ordinal);
        Assert.Equal(["Kind: functional → constraint", "Estimate: none → 5"], page.FindAll(".change").Select(Change));
        Assert.Equal("Not changed: Title, Text.", page.Find(".reader .hint").TextContent);
        await _api.Received(1).GetVersionsAsync("WREQ", _requirement.Id, Arg.Any<CancellationToken>());
        await _api.DidNotReceive().GetVersionAsync("WREQ", _requirement.Id, 1, Arg.Any<CancellationToken>());

        Assert.Empty(page.FindAll(".panel .history"));
        Follow(page, ".reader .close");
        Assert.Equal($"http://localhost/projects/WREQ/items?path=~/items&item={_requirement.Id}", Navigation.Uri);
    }

    [Fact]
    public void Any_two_versions_can_be_compared_and_the_address_holds_them()
    {
        var page = Open($"/projects/WREQ/history?item={_requirement.Id}");

        page.Find("#from-version").Change("1");

        Assert.EndsWith($"/history?item={_requirement.Id}&from=1&to=3", Navigation.Uri, StringComparison.Ordinal);
        Assert.Equal(["Title", "Kind", "Estimate", "Text"], page.FindAll(".change h3").Select(e => e.TextContent));
        Assert.Equal("The list is **sorted** by titlepath.", page.Find(".change:last-of-type .diff").TextContent.Trim()); // as written, not formatted
        Assert.Equal(("title", "path"), (page.Find(".change:last-of-type del").TextContent, page.Find(".change:last-of-type ins").TextContent));

        page.FindAll(".tree button")[1].Click(); // what changed in version 2
        Assert.EndsWith("&from=1&to=2", Navigation.Uri, StringComparison.Ordinal);
        Assert.Equal(["Title", "Text"], page.FindAll(".change h3").Select(e => e.TextContent));

        // The older one is always on the left, also when the address or a choice says otherwise.
        Assert.Equal(["Title", "Text"], Open($"/projects/WREQ/history?item={_requirement.Id}&from=2&to=1").FindAll(".change h3").Select(e => e.TextContent));
        Assert.Equal("1", page.Find("#from-version").GetAttribute("value"));
    }

    [Fact]
    public void An_old_version_can_be_read_in_full()
    {
        var page = Open($"/projects/WREQ/history?item={_requirement.Id}&from=1&to=2");
        Button(page, "Read version 2 in full").Click();
        Assert.EndsWith($"/history?item={_requirement.Id}&to=2", Navigation.Uri, StringComparison.Ordinal);
        Assert.Equal(["Title", "Kind", "Text"], page.FindAll(".old h3").Select(e => e.TextContent));
        Assert.Equal("sorted", page.Find(".old .markdown strong").TextContent);

        Button(page, "Show what changed in it").Click();
        Assert.Contains("&from=1", Navigation.Uri, StringComparison.Ordinal);
        Assert.Equal(["Title", "Text"], page.FindAll(".change h3").Select(e => e.TextContent));

        page.FindAll(".tree button")[2].Click(); // the first version has nothing to be compared with
        Assert.EndsWith("&to=1", Navigation.Uri, StringComparison.Ordinal);
        Assert.Equal("Find items", page.Find(".old p").TextContent);
        Assert.Empty(page.FindAll(".versions .link"));
    }

    [Fact]
    public void An_item_with_one_version_shows_that_one()
    {
        var page = Open($"/projects/WREQ/history?item={_requirement.Id}&from=1&to=3");

        Navigation.NavigateTo($"/projects/WREQ/history?item={_other.Id}&from=1&to=9"); // versions it does not have

        Assert.Equal("The only version so far.", page.Find(".versions .hint").TextContent);
        Assert.Equal(["Fast reads", "Within 200 ms"], page.FindAll(".old p").Select(e => e.TextContent));
    }

    [Fact]
    public void The_versions_to_compare_do_not_stay_in_the_address_of_other_views_and_items()
    {
        var page = Open($"/projects/WREQ/history?item={_requirement.Id}&from=1&to=2");

        Assert.All(page.FindAll(".top nav a, .reader .close"), link => Assert.EndsWith($"?item={_requirement.Id}", link.GetAttribute("href"), StringComparison.Ordinal));
        Navigation.NavigateTo("/projects/WREQ/history");
        Assert.Contains("Select an item", page.Find(".reader").TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_change_of_the_item_reads_its_versions_again()
    {
        var page = Open($"/projects/WREQ/history?item={_requirement.Id}");
        var approved = _requirement with { Revision = 8, Status = "approved" };
        _api.SetStatusAsync("WREQ", _requirement.Id, Arg.Any<StatusChange>(), Arg.Any<CancellationToken>()).Returns(approved);
        _api.GetItemsAsync("WREQ", Arg.Any<CancellationToken>()).Returns([approved, _other]);
        Versions(_requirement, "approved", "approved", "approved");

        page.Find("#status").Change("approved");

        Assert.StartsWith("Version 3approved", string.Concat(page.Find(".tree button").TextContent.Split('\n').Select(t => t.Trim())), StringComparison.Ordinal);
        await _api.Received(2).GetVersionsAsync("WREQ", _requirement.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public void A_failed_request_can_be_tried_again()
    {
        _api.GetVersionAsync("WREQ", _requirement.Id, 2, Arg.Any<CancellationToken>()).ThrowsAsync(new WreqApiException("Cannot reach the wreq API."));
        var page = Open($"/projects/WREQ/history?item={_requirement.Id}");
        Assert.Contains("Cannot reach the wreq API.", page.Find(".reader [role=alert]").TextContent, StringComparison.Ordinal);

        Store(_requirement, 2, ("title", "Search items"), ("kind", "functional"));
        Button(page, "Try again").Click();

        Assert.NotEmpty(page.FindAll(".change"));
    }

    // A comparison in one line, without the line breaks of the page's source.
    private static string Change(IElement change) => $"{change.QuerySelector("h3")!.TextContent}: {change.QuerySelector("p")!.TextContent.Trim()}";

    private void Versions(Item item, params string[] statuses) => _api.GetVersionsAsync("WREQ", item.Id, Arg.Any<CancellationToken>())
        .Returns([.. statuses.Select((status, i) => new VersionSummary(i + 1, status, new DateTime(2026, 12, i + 1, 10, 30, 0, DateTimeKind.Utc), SignedIn.Ana))]);

    private void Store(Item item, int version, params (string Name, object Value)[] fields) => _api.GetVersionAsync("WREQ", item.Id, version, Arg.Any<CancellationToken>())
        .Returns(new ItemVersion(version, "approved", fields.ToDictionary(f => f.Name, f => JsonSerializer.SerializeToElement(f.Value))));

    private static IElement Button(IRenderedComponent<Routes> page, string text) => page.FindAll("button").Single(b => b.TextContent.Trim() == text);

    private void Follow(IRenderedComponent<Routes> page, string link) => Navigation.NavigateTo(page.Find(link).GetAttribute("href")!);

    private IRenderedComponent<Routes> Open(string address)
    {
        Navigation.NavigateTo(address);
        return Render<Routes>();
    }
}
