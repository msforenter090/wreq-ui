using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Components.Routing;
using NSubstitute;
using Wreq.Web.Api;

namespace Wreq.Web.Tests.Pages;

public sealed class HistoryViewTests : PageTest
{
    private static readonly Guid _req1 = SmallProject.IdOf("REQ-1");

    private readonly SmallProject _project = new SmallProject()
        .With("~/a", "REQ-1", "REQ-2").Set("REQ-1", "text", "Third")
        .Change("REQ-1", item => item with { Version = 3, Revision = 9 });

    private readonly List<ItemVersion> _versions =
        [Version(1, "approved", "Ana"), Version(2, "obsolete", "Ben"), Version(3, "draft", "Ana")];

    private readonly List<StatusChange> _changes =
        [new(1, "draft", "approved", At(1, 10), new("Ana")), new(2, "draft", "approved", At(2, 10), new("Ana")), new(2, "approved", "obsolete", At(2, 11), new("Ben"))];

    public HistoryViewTests()
    {
        Histories.ListVersionsAsync("SHOP", _req1, Arg.Any<CancellationToken>()).Returns(_ => ApiResult.Of<IReadOnlyList<ItemVersion>>([.. _versions]));
        Histories.ListStatusChangesAsync("SHOP", _req1, Arg.Any<CancellationToken>()).Returns(_ => ApiResult.Of<IReadOnlyList<StatusChange>>([.. _changes]));
        Answer(1, new { title = "Pay", kind = "functional", priority = "should", estimate = 3, text = "Paid in 30 days" });
        Answer(2, new { title = "Pay", kind = "functional", priority = "must", text = "Paid in **14** days\n\n# Later", rationale = "Why" });
        Answer(3, new { title = "Pay later", kind = "functional", priority = "must", text = "Paid in **14** days\n\n# Later", rationale = "Why" });
    }

    // AC-51
    [Fact]
    public async Task Any_two_versions_are_compared()
    {
        var page = Open("&from=1&to=3");

        Assert.Equal(["Title", "Priority", "Estimate", "Text", "Rationale"], Texts(page, ".changed h3"));
        Assert.Equal(["should → must", "3 → None"], Texts(page, ".changed > p:not(.hint)"));
        Assert.Equal("Pay{ later}", Both(page, 0));
        Assert.Equal("Paid in [30]{**14**} days{\n\n# Later}", Both(page, 1));
        Assert.Equal("{Why}", Both(page, 2));
        Assert.Equal("Unchanged: Kind", page.Find(".changed > .hint").TextContent);
        Assert.Equal(["1", "3"], page.FindAll(".limits select").Select(select => select.GetAttribute("value")));
        await Histories.Received(1).GetVersionAsync("SHOP", _req1, 1, Arg.Any<CancellationToken>());
        await Histories.Received(1).GetVersionAsync("SHOP", _req1, 3, Arg.Any<CancellationToken>());
        await Histories.ReceivedWithAnyArgs(2).GetVersionAsync(default!, default, default, default);

        // Others are chosen in the lists, and are then in the address.
        page.FindAll(".limits select")[0].Change("2");

        Assert.Equal($"/projects/SHOP/history?item={_req1}&from=2&to=3", Address);
        Assert.Equal(["Title"], Texts(page, ".changed h3"));
        Assert.Equal("Unchanged: Kind, Priority, Text, Rationale", page.Find(".changed > .hint").TextContent);

        page.FindAll(".limits select")[1].Change("2");

        Assert.Equal($"/projects/SHOP/history?item={_req1}&from=2&to=2", Address);
        Assert.Equal(["Nothing is different between these two versions."], Texts(page, ".changed p"));
        await Reader.Received(1).ReadAsync("SHOP", Arg.Any<CancellationToken>());
    }

    [Fact]
    public void It_opens_from_the_details_with_the_last_change_and_closes_again()
    {
        var page = OpenProject(_project, $"/projects/SHOP/items?q=title&item={_req1}");

        Follow(page, "History", ".details");

        Assert.Equal($"/projects/SHOP/history?q=title&item={_req1}", Address);
        Assert.Equal("History of REQ-1", page.Find("h2").TextContent);
        JSInterop.VerifyFocusAsyncInvoke();
        Assert.Equal(["2", "3"], page.FindAll(".limits select").Select(select => select.GetAttribute("value")));
        Assert.Equal(["Title"], Texts(page, ".changed h3"));
        Assert.Equal("What changed in version 3", page.Find(".versions [aria-current=true]").GetAttribute("aria-label"));
        Assert.Empty(page.FindAll("table, .tabs [aria-current], [aria-label='Close the details']"));
        Assert.DoesNotContain("History", Texts(page, ".details a"));

        Follow(page, "Close", ".bar");

        Assert.Equal($"/projects/SHOP/items?q=title&item={_req1}", Address);
    }

    // AC-76
    [Fact]
    public void Each_version_says_who_made_it_and_how_its_status_changed()
    {
        var page = Open("");

        Assert.Equal(
            [
                "Version 3 draft Ana, 2027-01-03 10:30 What changed Read",
                "Version 2 obsolete Ben, 2027-01-02 10:30 draft → approved Ana, 2027-01-02 11:00 approved → obsolete Ben, 2027-01-02 12:00 What changed Read",
                "Version 1 approved Ana, 2027-01-01 10:30 draft → approved Ana, 2027-01-01 11:00 Read",
            ],
            Texts(page, ".versions li"));

        Go(page.Find("[aria-label='What changed in version 2']").GetAttribute("href")!);

        Assert.Equal($"/projects/SHOP/history?item={_req1}&from=1&to=2", Address);
        Assert.Equal(["Priority", "Estimate", "Text", "Rationale"], Texts(page, ".changed h3"));
    }

    // AC-57
    [Fact]
    public async Task An_old_version_is_read_in_full()
    {
        var page = Open("");

        Go(page.Find("[aria-label='Read version 2']").GetAttribute("href")!);

        Assert.Equal($"/projects/SHOP/history?item={_req1}&version=2", Address);
        Assert.Equal("Pay version 2", Text(page.Find(".sides h3")));
        Assert.Equal(["Kind", "Priority", "Text", "Rationale"], Texts(page, ".history dt"));
        Assert.Equal(["functional", "must", "Paid in 14 days Later", "Why"], Texts(page, ".history dd"));
        Assert.Equal("14", page.Find(".history dd strong").TextContent);
        Assert.Equal("Read version 2", page.Find(".versions [aria-current=true]").GetAttribute("aria-label"));
        Assert.Empty(page.FindAll(".changed, .limits"));

        // The details still have the newest one.
        Assert.Contains("Third", page.Find(".details dl").TextContent);

        // Two of the three were for the last change, which was shown before.
        await Histories.ReceivedWithAnyArgs(3).GetVersionAsync(default!, default, default, default);
    }

    [Theory]
    [InlineData("&from=7&to=3", "REQ-1 has no version 7.")]
    [InlineData("&from=1&to=8", "REQ-1 has no version 8.")]
    [InlineData("&version=99", "REQ-1 has no version 99.")]
    [InlineData("&to=1", "This is the first version, so there is nothing to compare it with yet.")]
    public async Task What_cannot_be_shown_is_explained(string versions, string words)
    {
        var page = Open(versions);

        Assert.Equal(words, page.Find(".sides > div p").TextContent);
        Assert.Equal(3, page.FindAll(".versions li").Count);
        await Histories.DidNotReceiveWithAnyArgs().GetVersionAsync(default!, default, default, default);
    }

    // What is in the address can be anything.
    [Theory]
    [InlineData("&from=x&to=-3&version=0")]
    [InlineData("&from=99999999999&version=")]
    public void What_is_no_version_does_not_count(string versions) =>
        Assert.Equal(["2", "3"], Open(versions).FindAll(".limits select").Select(select => select.GetAttribute("value")));

    [Fact]
    public void An_item_with_one_version_has_nothing_to_compare()
    {
        _versions.RemoveRange(1, 2);
        _changes.Clear();

        var page = Open("");

        Assert.Equal(["Version 1 approved Ana, 2027-01-01 10:30 Read"], Texts(page, ".versions li"));
        Assert.Equal("This is the first version, so there is nothing to compare it with yet.", page.Find(".sides > div p").TextContent);
    }

    // AC-76: the details beside it can change the status.
    [Fact]
    public async Task A_change_in_the_details_is_in_the_history_at_once()
    {
        Items.ChangeStatusAsync("SHOP", _req1, 9, "approved", Arg.Any<CancellationToken>()).Returns(_ =>
        {
            _project.Change("REQ-1", item => item with { Status = "approved", Revision = 10 });
            _versions[2] = _versions[2] with { Status = "approved" };
            _changes.Add(new(3, "draft", "approved", At(3, 12), new("Ben")));
            return ApiResult.Success;
        });
        var page = Open("&from=1&to=3");

        Click(page, "approved");

        Assert.Equal("Version 3 approved Ana, 2027-01-03 10:30 draft → approved Ben, 2027-01-03 13:00 What changed Read", Text(page.Find(".versions li")));
        Assert.Equal(["1", "3"], page.FindAll(".limits select").Select(select => select.GetAttribute("value")));
        await Histories.Received(2).ListVersionsAsync("SHOP", _req1, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_same_address_is_read_once()
    {
        var page = Open("");

        await SearchAsync(page, "x");
        Go($"/projects/SHOP/history?q=x&item={_req1}");
        Go($"/projects/SHOP/history?q=y&item={_req1}");

        // Closed and opened again is twice.
        await Histories.Received(2).ListVersionsAsync("SHOP", _req1, Arg.Any<CancellationToken>());
    }

    [Fact]
    public void The_history_of_another_item_starts_with_its_own_last_change()
    {
        var req2 = SmallProject.IdOf("REQ-2");
        _project.Link("derivesFrom", "REQ-1", "REQ-2");
        Histories.ListVersionsAsync("SHOP", req2, Arg.Any<CancellationToken>()).Returns(ApiResult.Of<IReadOnlyList<ItemVersion>>([Version(1, "draft", "Ben")]));
        Histories.ListStatusChangesAsync("SHOP", req2, Arg.Any<CancellationToken>()).Returns(ApiResult.Of<IReadOnlyList<StatusChange>>([]));
        var page = Open("&from=1&to=3");

        Follow(page, "REQ-2 Title of REQ-2", ".details");

        Assert.Equal($"/projects/SHOP/history?item={req2}", Address);
        Assert.Equal("History of REQ-2", page.Find("h2").TextContent);
        Assert.Equal(["Version 1 draft Ben, 2027-01-01 10:30 Read"], Texts(page, ".versions li"));
    }

    // Somebody clicks fast, and the first answer comes last.
    [Fact]
    public async Task A_late_answer_does_not_replace_a_newer_one()
    {
        var late = new TaskCompletionSource<ApiResult<VersionContent>>();
        var page = Open("");
        Histories.GetVersionAsync("SHOP", _req1, 1, Arg.Any<CancellationToken>()).Returns(late.Task);

        Go($"/projects/SHOP/history?item={_req1}&version=1");
        Go($"/projects/SHOP/history?item={_req1}&version=2");

        // Within the page, so that the answer is used before this goes on.
        await page.InvokeAsync(() => late.SetResult(Content(1, new { title = "Late" })));

        Assert.Equal("Pay version 2", Text(page.Find(".sides h3")));
    }

    [Fact]
    public void A_failure_is_explained_and_can_be_tried_again()
    {
        Histories.GetVersionAsync("SHOP", _req1, 2, Arg.Any<CancellationToken>()).Returns(NoAnswer);
        var page = Open("");
        Assert.Equal(NoAnswer.Message, page.Find(".history [role=alert] p").TextContent);
        Assert.Empty(page.FindAll(".sides"));

        Answer(2, new { title = "Pay" });
        Click(page, "Try again");

        Assert.Empty(page.FindAll("[role=alert]"));
        Assert.Equal(3, page.FindAll(".versions li").Count);
    }

    [Theory]
    [InlineData("versions")]
    [InlineData("changes")]
    public void Without_the_versions_or_the_changes_nothing_is_shown(string missing)
    {
        if (missing == "versions")
        {
            Histories.ListVersionsAsync("SHOP", _req1, Arg.Any<CancellationToken>()).Returns(NoAnswer);
        }
        else
        {
            Histories.ListStatusChangesAsync("SHOP", _req1, Arg.Any<CancellationToken>()).Returns(NoAnswer);
        }

        var page = Open("");

        Assert.Equal(NoAnswer.Message, page.Find(".history [role=alert] p").TextContent);
        Assert.Empty(page.FindAll(".sides"));
    }

    [Fact]
    public void Closing_leads_back_to_the_text_that_was_read()
    {
        var page = OpenProject(_project, $"/projects/SHOP/3d?item={_req1}");
        Follow(page, "Read", ".details");
        Follow(page, "History", ".details");

        Follow(page, "Close", ".bar");
        Assert.Equal($"/projects/SHOP/read?item={_req1}", Address);

        Follow(page, "Close", ".bar");
        Assert.Equal($"/projects/SHOP/3d?item={_req1}", Address);
    }

    [Fact]
    public async Task Who_searches_sees_what_was_found_in_the_view_before()
    {
        var page = OpenProject(_project, $"/projects/SHOP/items?item={_req1}");
        Follow(page, "History", ".details");

        await SearchAsync(page, "req-2");

        Assert.Equal($"/projects/SHOP/items?q=req-2&item={_req1}", Address);
        Assert.Equal(["REQ-2"], Texts(page, "tbody code"));
    }

    [Theory]
    [InlineData("/history")]
    [InlineData("/history?item=nothing")]
    public void Without_an_item_there_is_no_history(string address)
    {
        var page = OpenProject(_project, "/projects/SHOP" + address);

        Assert.Equal("No item is selected.", page.Find(".history p").TextContent);
    }

    // AC-22
    [Fact]
    public void HTML_in_an_old_text_is_shown_as_text()
    {
        Answer(2, new { title = "<i>a</i>", kind = "<b>", text = "<script>1</script>" });
        Answer(3, new { title = "<i>b</i>", kind = "<u>", text = "<script>2</script>" });

        var page = Open("");
        Assert.Equal("<i>[a]{b}</i>", System.Net.WebUtility.HtmlDecode(Both(page, 0)));
        Assert.Empty(page.FindAll(".history :is(script, i, b, u)"));

        Go($"/projects/SHOP/history?item={_req1}&version=2");
        Assert.Equal(["<b>", "<script>1</script>"], Texts(page, ".history dd"));
        Assert.Empty(page.FindAll(".history :is(script, i, b, u)"));
    }

    // Otherwise it would look as if nothing was different.
    [Fact]
    public void An_added_line_break_can_be_seen()
    {
        Answer(2, new { title = "Pay", text = "One.\nTwo." });
        Answer(3, new { title = "Pay", text = "One.\n\nTwo." });

        Assert.Equal("One.\n{↵\n}Two.", Both(Open(""), 0));
    }

    // An agent can have sent the text from another system.
    [Fact]
    public void How_a_line_ends_is_no_difference()
    {
        Answer(2, new { title = "Pay", text = "One.\r\nTwo." });
        Answer(3, new { title = "Pay", text = "One.\nTwo." });

        Assert.Equal(["Nothing is different between these two versions."], Texts(Open(""), ".changed p"));
    }

    [Fact]
    public void Lines_without_a_change_can_be_opened()
    {
        var lines = string.Join('\n', Enumerable.Range(1, 9).Select(number => $"Line {number}"));
        Answer(2, new { title = "Pay", text = lines + "\nold" });
        Answer(3, new { title = "Pay", text = lines + "\nnew" });

        var page = Open("");

        Assert.Equal("6 unchanged lines", page.Find(".both details summary").TextContent);
        Assert.Equal("Line 1\nLine 2\nLine 3\nLine 4\nLine 5\nLine 6\n", page.Find(".both details div").TextContent);
        Assert.Equal("Line 7\nLine 8\nLine 9\n[old]{new}", Show(page.Find(".both > div")));
    }

    private static DateTime At(int day, int hour) => new(2027, 1, day, hour, 0, 0, DateTimeKind.Utc);

    private static ItemVersion Version(int number, string status, string author) => new(number, status, At(number, 9).AddMinutes(30), new(author));

    private static VersionContent Content(int version, object fields) =>
        new(version, JsonSerializer.SerializeToElement(fields).EnumerateObject().ToDictionary(field => field.Name, field => field.Value));

    private static string Both(IRenderedComponent<Router> page, int index) => Show(page.FindAll(".both")[index]);

    private static string Show(AngleSharp.Dom.IElement element) => string.Concat(element.InnerHtml
        .Replace("<del>", "[").Replace("</del>", "]").Replace("<ins>", "{").Replace("</ins>", "}").Replace("<div>", "").Replace("</div>", ""));

    private void Answer(int version, object fields) =>
        Histories.GetVersionAsync("SHOP", _req1, version, Arg.Any<CancellationToken>()).Returns(Content(version, fields));

    private IRenderedComponent<Router> Open(string versions) => OpenProject(_project, $"/projects/SHOP/history?item={_req1}{versions}");
}
