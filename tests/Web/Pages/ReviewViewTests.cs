using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.AspNetCore.Components.Web;
using NSubstitute;
using Wreq.Web.Api;

namespace Wreq.Web.Tests.Pages;

public sealed class ReviewViewTests : PageTest
{
    private const string Stale = "REQ-1 was changed in the meantime, so the link was not confirmed. This is what is different now.";

    // Two links to REQ-1 and one to REQ-2, which both have changed since.
    private readonly SmallProject _project = new SmallProject()
        .With("~/a", "REQ-1", "REQ-2", "REQ-3", "AC-1", "AC-2", "AC-3", "SCR-1")
        .Change("REQ-1", item => item with { Version = 2, Revision = 4, Status = "approved" })
        .Change("REQ-2", item => item with { Version = 2, Revision = 4, Status = "approved" })
        .Link("verifies", "AC-1", "REQ-1", suspect: true).Link("implements", "SCR-1", "REQ-1", suspect: true)
        .Link("verifies", "AC-2", "REQ-2", suspect: true).Link("verifies", "AC-3", "REQ-3");

    public ReviewViewTests()
    {
        Histories.GetVersionAsync("SHOP", Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            var fields = new { title = "Pay", text = $"Paid within {call.ArgAt<int>(2) * 10} days" };
            return new VersionContent(call.ArgAt<int>(2), JsonSerializer.SerializeToElement(fields).EnumerateObject().ToDictionary(field => field.Name, field => field.Value));
        });
        Links.ReviewAsync("SHOP", Arg.Any<Guid>(), 2, Arg.Any<CancellationToken>()).Returns(call =>
        {
            Confirm(call.ArgAt<Guid>(1));
            return ApiResult.Success;
        });
    }

    // AC-47
    [Fact]
    public void All_suspect_links_are_listed_with_both_items()
    {
        var page = OpenProject(_project, "/projects/SHOP");
        Assert.Equal("Review 3 suspect", Text(page.Find(".tabs a:last-child")));

        Follow(page, "Review 3 suspect", ".tabs");

        Assert.Equal(
            [
                "REQ-1 Title of REQ-1 version 2, approved Verifies AC-1 Title of AC-1 Implements SCR-1 Title of SCR-1",
                "REQ-2 Title of REQ-2 version 2, approved Verifies AC-2 Title of AC-2",
            ],
            Texts(page, ".suspects ol > li"));
        Assert.Equal("Review 3 suspect", Text(page.Find(".tabs [aria-current=page]")));

        // The first one is open, and the item that may not fit any more is beside it.
        Assert.Equal(AddressOf("AC-1", "REQ-1"), Address);
        Assert.Equal("AC-1 Title of AC-1", Text(page.Find(".suspects [aria-current=true]")));
        Assert.Equal("Title of AC-1", page.Find(".details h2").TextContent);
    }

    // AC-48
    [Fact]
    public async Task What_has_changed_since_the_last_review_is_shown()
    {
        var page = Open("SCR-1", "REQ-1");

        Assert.Equal("SCR-1 implements REQ-1", page.Find(".review h2").TextContent);
        Assert.Equal(
            "SCR-1 Title of SCR-1 was last checked against version 1 of REQ-1 Title of REQ-1 , which is now at version 2.",
            Text(page.Find(".sides > div > p")));
        Assert.Equal(["Text"], Texts(page, ".changed h3"));
        Assert.Equal(["10"], Texts(page, ".both del"));
        Assert.Equal(["20"], Texts(page, ".both ins"));
        await Histories.Received(1).GetVersionAsync("SHOP", SmallProject.IdOf("REQ-1"), 1, Arg.Any<CancellationToken>());
        await Histories.Received(1).GetVersionAsync("SHOP", SmallProject.IdOf("REQ-1"), 2, Arg.Any<CancellationToken>());

        // Another link to the same change does not read it again.
        Go(AddressOf("AC-1", "REQ-1"));
        Assert.Equal("AC-1 verifies REQ-1", page.Find(".review h2").TextContent);
        await Histories.ReceivedWithAnyArgs(2).GetVersionAsync(default!, default, default, default);
    }

    // AC-49
    [Fact]
    public async Task A_confirmed_link_is_gone_and_the_next_one_is_shown()
    {
        var page = Open("AC-1", "REQ-1");
        var links = new[] { ("AC-1", "REQ-1"), ("SCR-1", "REQ-1"), ("AC-2", "REQ-2") }.Select(ends => _project.LinkOf(ends.Item1, ends.Item2).Id).ToList();

        Click(page, "Still valid");

        Assert.Equal(AddressOf("SCR-1", "REQ-1"), Address);
        Assert.Equal(["SCR-1 Title of SCR-1", "AC-2 Title of AC-2"], Texts(page, ".suspects li li a"));
        Assert.Equal("Title of SCR-1", page.Find(".details h2").TextContent);
        JSInterop.VerifyFocusAsyncInvoke();

        // After the last link of an item, the next changed item is shown.
        Click(page, "Still valid");
        Assert.Equal("AC-2 verifies REQ-2", page.Find(".review h2").TextContent);

        Click(page, "Still valid");
        Assert.Equal("Nothing to review", page.Find(".review h2").TextContent);
        Assert.Equal("Review", Text(page.Find(".tabs [aria-current=page]")));
        Assert.Equal($"/projects/SHOP/review?item={SmallProject.IdOf("AC-2")}", Address);
        foreach (var link in links)
        {
            await Links.Received(1).ReviewAsync("SHOP", link, 2, CancellationToken.None);
        }

        await Links.ReceivedWithAnyArgs(3).ReviewAsync(default!, default, default, default);
        await Reader.Received(4).ReadAsync("SHOP", Arg.Any<CancellationToken>());
    }

    // AC-50
    [Theory]
    [InlineData("draft")]
    [InlineData("in-review")]
    public async Task A_link_cannot_be_confirmed_until_its_target_is_approved(string status)
    {
        _project.Change("REQ-1", item => item with { Status = status });
        Items.ChangeStatusAsync("SHOP", SmallProject.IdOf("REQ-1"), 4, "approved", Arg.Any<CancellationToken>()).Returns(_ =>
        {
            _project.Change("REQ-1", item => item with { Status = "approved", Revision = 5 });
            return ApiResult.Success;
        });
        var page = Open("AC-1", "REQ-1");

        Assert.StartsWith($"REQ-1 is {status}, so it can still change. This link can be confirmed when REQ-1 is approved.", Text(page.Find(".decision")));
        Assert.Equal(["20"], Texts(page, ".both ins"));
        Assert.DoesNotContain("Still valid", Texts(page, "button"));

        Follow(page, "Show REQ-1 in the details", ".decision");
        Assert.Equal(AddressOf("AC-1", "REQ-1", selected: "REQ-1"), Address);
        Click(page, "Approve");
        Click(page, "Still valid");

        await Links.ReceivedWithAnyArgs(1).ReviewAsync(default!, default, default, default);
    }

    // AC-56
    [Theory]
    [InlineData("link.staleReview")]
    [InlineData("link.concurrentUpdate")]
    public async Task A_change_during_the_review_is_shown_and_nothing_is_confirmed(string code)
    {
        Links.ReviewAsync("SHOP", Arg.Any<Guid>(), 2, Arg.Any<CancellationToken>()).Returns(_ =>
        {
            _project.Change("REQ-1", item => item with { Version = 3, Revision = 6, Status = "draft" });
            foreach (var from in new[] { "AC-1", "SCR-1" })
            {
                _project.ChangeLink(from, "REQ-1", link => link with { To = link.To with { Version = 3 } });
            }

            return new ApiError(ApiErrorKind.Refused, "REQ-1 is at version 3.", code);
        });
        var page = Open("AC-1", "REQ-1");

        Click(page, "Still valid");

        Assert.Equal(Stale, page.Find(".review [role=alert]").TextContent.Trim());
        Assert.Equal(AddressOf("AC-1", "REQ-1"), Address);
        Assert.Equal(["30"], Texts(page, ".both ins"));
        Assert.Equal(3, page.FindAll(".suspects li li").Count);
        Assert.StartsWith("REQ-1 is draft, so it can still change.", Text(page.Find(".decision")));

        // After that, the next try is about what is shown now.
        Links.ReviewAsync("SHOP", Arg.Any<Guid>(), 3, Arg.Any<CancellationToken>()).Returns(ApiResult.Success);
        _project.Change("REQ-1", item => item with { Revision = 7, Status = "approved" });
        Items.ChangeStatusAsync(default!, default, default, default!, default).ReturnsForAnyArgs(ApiResult.Success);
        Click(page, "Approve");
        Click(page, "Still valid");
        await Links.Received(1).ReviewAsync("SHOP", _project.LinkOf("AC-1", "REQ-1").Id, 3, CancellationToken.None);
    }

    [Fact]
    public void A_target_that_was_set_back_in_the_meantime_is_explained_once()
    {
        Links.ReviewAsync("SHOP", Arg.Any<Guid>(), 2, Arg.Any<CancellationToken>()).Returns(_ =>
        {
            _project.Change("REQ-1", item => item with { Revision = 6, Status = "draft" });
            return new ApiError(ApiErrorKind.Refused, "REQ-1 has the status 'draft'.", "link.targetNotReady");
        });
        var page = Open("AC-1", "REQ-1");

        Click(page, "Still valid");

        Assert.StartsWith("REQ-1 is draft, so it can still change.", Text(page.Find(".decision")));
        Assert.Empty(page.FindAll("[role=alert]"));
    }

    [Fact]
    public async Task Without_an_answer_it_can_be_tried_again()
    {
        Links.ReviewAsync("SHOP", Arg.Any<Guid>(), 2, Arg.Any<CancellationToken>()).Returns(NoAnswer);
        var page = Open("AC-1", "REQ-1");

        Click(page, "Still valid");

        Assert.Equal(NoAnswer.Message, page.Find(".review [role=alert]").TextContent.Trim());
        Assert.False(page.Find(".decision button").HasAttribute("disabled"));
        Assert.Equal("Still valid", page.Find(".decision button").TextContent);
        await Reader.Received(1).ReadAsync("SHOP", Arg.Any<CancellationToken>());

        // The message is about this link, and not about the next one.
        Go(AddressOf("SCR-1", "REQ-1"));
        Assert.Empty(page.FindAll("[role=alert]"));
    }

    [Fact]
    public void A_link_that_was_removed_elsewhere_is_not_there_any_more()
    {
        Links.ReviewAsync("SHOP", Arg.Any<Guid>(), 2, Arg.Any<CancellationToken>()).Returns(_ =>
        {
            _project.ChangeLink("AC-1", "REQ-1", _ => null);
            return new ApiError(ApiErrorKind.NotFound, "There is no such link.", "link.notFound");
        });
        var page = Open("AC-1", "REQ-1");

        Click(page, "Still valid");

        Assert.Equal("The link in the address is not in this project any more.", page.Find(".sides > div > p").TextContent);
        Assert.Equal(["SCR-1 Title of SCR-1", "AC-2 Title of AC-2"], Texts(page, ".suspects li li a"));
    }

    // Nobody has looked at the next link yet.
    [Fact]
    public async Task A_double_click_confirms_one_link()
    {
        var page = Open("AC-1", "REQ-1");

        page.Find(".decision button").Click(new MouseEventArgs { Detail = 1 });
        page.Find(".decision button").Click(new MouseEventArgs { Detail = 2 });

        await Links.ReceivedWithAnyArgs(1).ReviewAsync(default!, default, default, default);
        Assert.Equal(AddressOf("SCR-1", "REQ-1"), Address);
    }

    [Fact]
    public async Task Until_the_answer_is_there_another_click_does_nothing()
    {
        var answer = new TaskCompletionSource<ApiResult>();
        Links.ReviewAsync("SHOP", Arg.Any<Guid>(), 2, Arg.Any<CancellationToken>()).Returns(answer.Task);
        var page = Open("AC-1", "REQ-1");

        Click(page, "Still valid");
        Assert.True(page.Find(".decision button").HasAttribute("disabled"));
        Click(page, "Still valid");

        // The user goes on, and stays there when the answer comes.
        Go(AddressOf("AC-2", "REQ-2"));
        await page.InvokeAsync(() =>
        {
            Confirm(_project.LinkOf("AC-1", "REQ-1").Id);
            answer.SetResult(ApiResult.Success);
        });

        Assert.Equal(AddressOf("AC-2", "REQ-2"), Address);
        Assert.Equal(["SCR-1 Title of SCR-1", "AC-2 Title of AC-2"], Texts(page, ".suspects li li a"));
        Assert.False(page.Find(".decision button").HasAttribute("disabled"));
        await Links.ReceivedWithAnyArgs(1).ReviewAsync(default!, default, default, default);
    }

    // What nobody can see cannot be confirmed.
    [Fact]
    public void Without_the_difference_there_is_no_button()
    {
        Histories.GetVersionAsync("SHOP", Arg.Any<Guid>(), 1, Arg.Any<CancellationToken>()).Returns(NoAnswer);
        var page = Open("AC-1", "REQ-1");

        Assert.Equal(NoAnswer.Message, page.Find(".review [role=alert] p").TextContent);
        Assert.Empty(page.FindAll(".decision"));
    }

    // REQ-35: editing the item that links does not confirm the link.
    [Fact]
    public async Task An_item_is_edited_beside_the_change()
    {
        Items.UpdateAsync(default!, default, default, default!, default!, default).ReturnsForAnyArgs(ApiResult.Success);
        var page = Open("AC-1", "REQ-1");

        Click(page, "Edit");
        Assert.Equal(["20"], Texts(page, ".both ins"));
        Type(page, "Title", "Fits again");
        _project.Set("AC-1", "title", "Fits again").Change("AC-1", item => item with { Revision = 2 });
        await page.Find(".item-form form").SubmitAsync();

        Assert.Equal(AddressOf("AC-1", "REQ-1"), Address);
        Assert.Equal("AC-1 Fits again", Text(page.Find(".suspects [aria-current=true]")));
        Assert.Equal("Still valid", page.Find(".decision button").TextContent);
        await Links.DidNotReceiveWithAnyArgs().ReviewAsync(default!, default, default, default);
    }

    // REQ-11
    [Fact]
    public void The_details_lead_to_the_review_of_a_link()
    {
        var page = OpenProject(_project, $"/projects/SHOP/items?item={SmallProject.IdOf("REQ-1")}");
        Assert.Equal(["Review the link to AC-1", "Review the link to SCR-1"], page.FindAll(".details .suspect a").Select(link => link.GetAttribute("aria-label")));

        Go(page.Find("[aria-label='Review the link to SCR-1']").GetAttribute("href")!);

        // It is open already, so there is nowhere to go.
        Assert.Equal(AddressOf("SCR-1", "REQ-1"), Address);
        Assert.Empty(page.FindAll(".details .suspect a"));
    }

    [Theory]
    [InlineData("REQ-2", "AC-2", "REQ-2")]
    [InlineData("SCR-1", "SCR-1", "REQ-1")]
    [InlineData("AC-3", "AC-1", "REQ-1")]
    public void The_tab_opens_a_link_of_the_selected_item(string selected, string from, string to)
    {
        var page = OpenProject(_project, $"/projects/SHOP?item={SmallProject.IdOf(selected)}");

        Follow(page, "Review 3 suspect", ".tabs");

        Assert.Equal(AddressOf(from, to), Address);
    }

    // REQ-23: another view keeps the form.
    [Fact]
    public void The_tab_does_not_close_a_form()
    {
        var page = OpenProject(_project, $"/projects/SHOP?item={SmallProject.IdOf("AC-3")}");
        Click(page, "Edit");

        Follow(page, "Review 3 suspect", ".tabs");

        Assert.Equal($"/projects/SHOP/review?item={SmallProject.IdOf("AC-3")}", Address);
        Assert.Equal("Edit AC-3", page.Find(".item-form h2").TextContent);
        Assert.Equal("AC-1 verifies REQ-1", page.Find(".review h2").TextContent);
    }

    [Fact]
    public void An_address_of_a_link_that_was_confirmed_says_so()
    {
        var page = Open("AC-3", "REQ-3");

        Assert.Equal("AC-3 verifies REQ-3", page.Find(".review h2").TextContent);
        Assert.Equal("This link is not suspect any more.", page.Find(".sides > div p").TextContent);
        Assert.Empty(page.FindAll(".decision, .changed"));
    }

    // REQ-9
    [Fact]
    public async Task A_search_limits_the_list()
    {
        var page = Open("AC-1", "REQ-1");

        await SearchAsync(page, "ac-2");
        Assert.Equal(["AC-2 Title of AC-2"], Texts(page, ".suspects li li a"));
        Assert.Equal("AC-1 verifies REQ-1", page.Find(".review h2").TextContent);
        Assert.Equal("Review 3 suspect", Text(page.Find(".tabs [aria-current=page]")));

        await SearchAsync(page, "req-3");
        Assert.Equal("No suspect link belongs to what was found.", page.Find(".suspects p").TextContent);
    }

    [Fact]
    public void Reading_and_the_history_lead_back_to_the_review()
    {
        _project.Set("REQ-1", "text", "Long");
        Histories.ListVersionsAsync("SHOP", Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(NoAnswer);
        Histories.ListStatusChangesAsync("SHOP", Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(NoAnswer);
        var page = OpenProject(_project, AddressOf("SCR-1", "REQ-1", selected: "REQ-1"));

        foreach (var view in new[] { "Read", "History" })
        {
            Follow(page, view, ".details");
            Follow(page, "Close", ".bar");
            Assert.Equal("Review 3 suspect", Text(page.Find(".tabs [aria-current=page]")));
        }
    }

    private string AddressOf(string from, string to, string? selected = null) =>
        $"/projects/SHOP/review?item={SmallProject.IdOf(selected ?? from)}&link={_project.LinkOf(from, to).Id}";

    private void Confirm(Guid link)
    {
        var content = _project.Read();
        var confirmed = content.Links.Single(one => one.Id == link);
        _project.ChangeLink(content[confirmed.From.Id].Number, content[confirmed.To.Id].Number, one => one with { Suspect = false, ReviewedVersion = one.To.Version });
    }

    private IRenderedComponent<Router> Open(string from, string to) => OpenProject(_project, AddressOf(from, to));
}
