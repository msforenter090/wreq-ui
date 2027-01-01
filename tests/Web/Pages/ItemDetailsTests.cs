using Bunit;
using Microsoft.AspNetCore.Components.Routing;
using NSubstitute;
using Wreq.Web.Api;

namespace Wreq.Web.Tests.Pages;

public sealed class ItemDetailsTests : PageTest
{
    private static readonly Guid _req1 = SmallProject.IdOf("REQ-1");
    private static readonly Guid _req2 = SmallProject.IdOf("REQ-2");

    private readonly SmallProject _project = new SmallProject().With("~/a", "REQ-1", "REQ-2").Change("REQ-1", item => item with { Version = 2, Revision = 7 });

    // REQ-15
    [Fact]
    public void The_fields_that_have_a_value_are_in_the_order_of_the_workflow()
    {
        _project.Set("REQ-1", "rationale", "Because").Set("REQ-1", "text", "Some **bold** words\n\n# Heading").Set("REQ-1", "estimate", 3).Set("REQ-1", "kind", "functional");

        var page = Open();

        Assert.Equal("Requirement REQ-1 in ~/a", Text(page.Find(".where span")));
        Assert.Equal("Version 2, changed 2027-01-01 09:30 History", Text(page.Find(".details .hint")));
        Assert.Equal($"/projects/SHOP/history?item={_req1}", page.Find(".details .hint a").GetAttribute("href"));
        Assert.Equal(["Kind", "Estimate", "Text", "Rationale"], Texts(page, "dt"));
        Assert.Equal(["functional", "3", "Some bold words Heading", "Because"], Texts(page, "dd"));
        Assert.Equal("bold", page.Find("dd strong").TextContent);
        Assert.Equal("Heading", page.Find("dd h3").TextContent);
        Assert.Equal($"/projects/SHOP/read?item={_req1}", page.Find(".actions a").GetAttribute("href"));
    }

    [Fact]
    public void Another_item_has_its_own_texts()
    {
        _project.Set("REQ-1", "text", "The first").Set("REQ-2", "text", "The second");
        var page = Open();

        Go($"/projects/SHOP?item={_req2}");

        Assert.Equal(["The second"], Texts(page, "dd"));
    }

    // AC-22
    [Fact]
    public void HTML_in_any_field_is_shown_as_text()
    {
        _project.Set("REQ-1", "text", "<script>alert(1)</script>\n\n![x](https://example.org/x.png) [y](javascript:alert(1))").Set("REQ-1", "kind", "<b>kind</b>").Set("REQ-1", "title", "<i>title</i>");

        var page = Open();

        Assert.Empty(page.FindAll(".details :is(script, img, b, i), dd a[href]"));
        Assert.Equal(["<b>kind</b>", "<script>alert(1)</script> x y"], Texts(page, "dd"));
        Assert.Equal("<i>title</i>", page.Find(".details h2").TextContent);
    }

    [Fact]
    public void An_item_without_texts_cannot_be_read_in_full_width() => Assert.Empty(Open().FindAll(".actions a"));

    // AC-23, AC-81
    [Fact]
    public async Task A_status_is_saved_at_once_and_the_project_is_read_again()
    {
        var answer = new TaskCompletionSource<ApiResult>();
        Items.ChangeStatusAsync("SHOP", _req1, 7, "approved", Arg.Any<CancellationToken>()).Returns(answer.Task);
        var page = Open();
        Assert.Equal(["Send to review", "Approve", "Edit", "Make obsolete"], Texts(page, ".actions button"));

        Click(page, "Approve");
        Assert.Equal("Status: approved", Status(page));

        // Until then, no other step can be chosen.
        Assert.Equal(["Send to review", "Approve", "Make obsolete"], Texts(page, ".actions button:disabled"));
        _project.Change("REQ-1", item => item with { Status = "approved", Revision = 8 });
        answer.SetResult(ApiResult.Success);

        page.WaitForAssertion(() => Assert.Equal(["Move to draft as version 3", "Change path", "Make obsolete"], Texts(page, ".actions button")));
        Assert.Equal("Status: approved", Status(page));
        JSInterop.VerifyFocusAsyncInvoke();
        Assert.Contains("approved", page.Find(".box .facts").TextContent);
        Assert.Empty(page.FindAll("[role=alert]"));
        await Items.ReceivedWithAnyArgs(1).ChangeStatusAsync(default!, default, default, default!, default);
        await Reader.Received(2).ReadAsync("SHOP", Arg.Any<CancellationToken>());
    }

    // AC-81, AC-85
    [Theory]
    [InlineData("draft", "Send to review", "Approve", "Edit", "Make obsolete")]
    [InlineData("in-review", "Approve", "Send back to draft")]
    [InlineData("approved", "Move to draft as version 3", "Change path", "Make obsolete")]
    public async Task The_buttons_say_what_can_be_done_with_an_item_of_this_status(string status, params string[] buttons)
    {
        Items.ChangeStatusAsync(default!, default, default, default!, default).ReturnsForAnyArgs(ApiResult.Success);
        _project.Change("REQ-1", item => item with { Status = status });

        var page = Open();

        Assert.Equal(buttons, Texts(page, ".actions button"));
        Assert.Equal(status == "approved" ? [] : [buttons[0]], Texts(page, ".actions .main"));
        Click(page, buttons.First(button => button.Contains("draft") || button == "Send to review"));
        await Items.Received(1).ChangeStatusAsync("SHOP", _req1, 7, status == "draft" ? "in-review" : "draft", Arg.Any<CancellationToken>());
    }

    // The next step is then in the same place.
    [Fact]
    public async Task The_second_click_of_a_double_click_does_nothing()
    {
        var page = Open();

        await page.Find(".actions .main").ClickAsync(new() { Detail = 2 });

        await Items.DidNotReceiveWithAnyArgs().ChangeStatusAsync(default!, default, default, default!, default);
    }

    // AC-29, and the example of REQ-21
    [Theory]
    [InlineData("approved", 1, "Version 3 marks 1 link to this item as suspect.")]
    [InlineData("approved", 2, "Version 3 marks 2 links to this item as suspect.")]
    [InlineData("approved", 0)]
    [InlineData("draft", 2)]
    [InlineData("in-review", 2)]
    public void What_a_new_version_puts_in_doubt_is_said_before(string status, int links, params string[] hints)
    {
        _project.With("~", "AC-1", "AC-2", "AC-3").Link("verifies", "AC-3", "REQ-1", suspect: true).Change("REQ-1", item => item with { Status = status });
        for (var i = 1; i <= links; i++)
        {
            _project.Link("verifies", $"AC-{i}", "REQ-1");
        }

        Assert.Equal(hints, Texts(Open(), ".actions .hint"));
    }

    [Fact]
    public void Without_a_way_back_to_draft_there_is_no_new_version_to_speak_of()
    {
        var usual = SmallProject.Usual;
        var project = new SmallProject(usual with { Flow = [.. usual.Flow.Where(step => step != new FlowStep("approved", "draft"))] })
            .With("~", "REQ-1", "AC-1").Link("verifies", "AC-1", "REQ-1").Change("REQ-1", item => item with { Status = "approved" });

        var page = OpenProject(project, $"/projects/SHOP?item={_req1}");

        Assert.Equal(["Change path", "Make obsolete"], Texts(page, ".actions button"));
        Assert.Empty(page.FindAll(".actions .hint"));
    }

    // AC-82
    [Fact]
    public async Task Obsolete_is_only_saved_after_a_question()
    {
        Items.ChangeStatusAsync(default!, default, default, default!, default).ReturnsForAnyArgs(ApiResult.Success);
        var page = Open();

        Click(page, "Make obsolete");
        Assert.Equal("Make REQ-1 obsolete", page.Find("dialog h2").TextContent);
        Click(page, "Cancel");
        Assert.Empty(page.FindAll("dialog"));
        await Items.DidNotReceiveWithAnyArgs().ChangeStatusAsync(default!, default, default, default!, default);

        // The question is about this item, and not about the next one.
        Click(page, "Make obsolete");
        Go($"/projects/SHOP?item={_req2}");
        Assert.Empty(page.FindAll("dialog"));
        Go($"/projects/SHOP?item={_req1}");
        Assert.Empty(page.FindAll("dialog"));

        Click(page, "Make obsolete");
        _project.Change("REQ-1", item => item with { Status = "obsolete", Revision = 8 });
        Click(page, "Make it obsolete");

        page.WaitForAssertion(() => Assert.Equal("Status: obsolete", Status(page)));
        Assert.Empty(page.FindAll("dialog"));
        await Items.Received(1).ChangeStatusAsync("SHOP", _req1, 7, "obsolete", Arg.Any<CancellationToken>());
    }

    // AC-83
    [Fact]
    public void An_obsolete_item_has_no_button_to_change_it()
    {
        _project.Change("REQ-1", item => item with { Status = "obsolete" });

        var page = Open();

        Assert.Equal("Status: obsolete", Status(page));
        Assert.Equal(["Remove"], Texts(page, ".actions button"));
    }

    [Fact]
    public void A_step_that_the_API_refuses_is_explained()
    {
        const string Why = "REQ-1 has the status 'draft'. From there it can only become in-review.";
        Items.ChangeStatusAsync(default!, default, default, default!, default)
            .ReturnsForAnyArgs(new ApiError(ApiErrorKind.Refused, Why, "item.noSuchStep"));
        var page = Open();

        Click(page, "Approve");

        Assert.Equal(Why, page.Find(".details [role=alert]").TextContent.Trim());
        Assert.Equal("Status: draft", Status(page));
    }

    // AC-24
    [Theory]
    [InlineData("item.staleRevision")]
    [InlineData("item.concurrentUpdate")]
    public async Task A_status_that_was_changed_elsewhere_is_shown_with_the_reason(string code)
    {
        Items.ChangeStatusAsync("SHOP", _req1, 7, "approved", Arg.Any<CancellationToken>())
            .Returns(new ApiError(ApiErrorKind.Refused, "The item is at revision 8.", code));
        var page = Open();
        _project.Change("REQ-1", item => item with { Status = "in-review", Revision = 8 });

        Click(page, "Approve");

        Assert.Equal(
            "The status was not saved, because the item was changed elsewhere in the meantime. This is its current state.",
            page.Find(".details [role=alert]").TextContent.Trim());
        Assert.Equal("Status: in-review", Status(page));
        await Reader.Received(2).ReadAsync("SHOP", Arg.Any<CancellationToken>());

        // The next try is based on what is shown now.
        Items.ChangeStatusAsync("SHOP", _req1, 8, "approved", Arg.Any<CancellationToken>()).Returns(ApiResult.Success);
        Click(page, "Approve");
        Assert.Empty(page.FindAll("[role=alert]"));
    }

    [Fact]
    public async Task Without_an_answer_the_status_is_what_it_was()
    {
        Items.ChangeStatusAsync("SHOP", _req1, 7, "approved", Arg.Any<CancellationToken>()).Returns(NoAnswer);
        var page = Open();

        Click(page, "Approve");

        Assert.Equal(NoAnswer.Message, page.Find(".details [role=alert]").TextContent.Trim());
        Assert.Equal("Status: draft", Status(page));
        await Reader.Received(1).ReadAsync("SHOP", Arg.Any<CancellationToken>());

        // The message is about this item, and not about the next one.
        Go($"/projects/SHOP?item={_req2}");
        Assert.Empty(page.FindAll("[role=alert]"));
    }

    [Fact]
    public async Task The_status_of_an_item_that_was_removed_elsewhere_shows_that_it_is_gone()
    {
        Items.ChangeStatusAsync("SHOP", _req2, 1, "approved", Arg.Any<CancellationToken>())
            .Returns(new ApiError(ApiErrorKind.NotFound, "There is no item.", "item.notFound"));
        var page = OpenProject(_project, $"/projects/SHOP?item={_req2}");
        Reader.ReadAsync("SHOP", Arg.Any<CancellationToken>()).Returns(_ => new SmallProject().With("~/a", "REQ-1").Read());

        Click(page, "Approve");

        Assert.Equal("This project has no item with the id in the address. It may have been removed.", page.Find(".details p").TextContent);
        await Reader.Received(2).ReadAsync("SHOP", Arg.Any<CancellationToken>());
    }

    // Otherwise the page would show the old status until somebody loads it again.
    [Fact]
    public void A_change_is_shown_although_the_user_has_gone_on_to_another_item()
    {
        var answer = new TaskCompletionSource<ApiResult>();
        Items.ChangeStatusAsync("SHOP", _req1, 7, "approved", Arg.Is<CancellationToken>(ct => !ct.CanBeCanceled)).Returns(answer.Task);
        var page = Open();
        Click(page, "Approve");
        Go($"/projects/SHOP?item={_req2}");
        Assert.Equal("Status: draft", Status(page));

        _project.Change("REQ-1", item => item with { Status = "approved", Revision = 8 });
        answer.SetResult(ApiResult.Success);

        page.WaitForAssertion(() => Assert.Contains("approved", page.Find(".box .facts").TextContent));
        Assert.Equal("Status: draft", Status(page));
    }

    private static string Status(IRenderedComponent<Router> page) => Text(page.Find(".state"));

    private IRenderedComponent<Router> Open() => OpenProject(_project, $"/projects/SHOP?item={_req1}");
}
