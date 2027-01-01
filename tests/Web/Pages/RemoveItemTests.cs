using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Wreq.Web.Api;
using Wreq.Web.Projects;

namespace Wreq.Web.Tests.Pages;

public sealed class RemoveItemTests : PageTest
{
    private static readonly Guid _req1 = SmallProject.IdOf("REQ-1");
    private static readonly Guid _req2 = SmallProject.IdOf("REQ-2");

    private readonly SmallProject _project = new SmallProject().With("~", "REQ-1", "REQ-2", "REQ-3", "AC-1", "AC-2")
        .Link("derivesFrom", "REQ-1", "REQ-3").Link("verifies", "AC-1", "REQ-1")
        .Change("REQ-1", item => item with { Status = "dropped", Revision = 7 });

    private readonly SmallProject _without = new SmallProject().With("~", "REQ-2", "REQ-3", "AC-1", "AC-2");

    // AC-77
    [Fact]
    public async Task An_obsolete_item_is_removed_after_a_question()
    {
        var removed = Removed();
        var page = Open(_req1);

        Click(page, "Remove");
        Assert.Equal("Remove REQ-1", page.Find("dialog h2").TextContent);
        Assert.Equal(
            "Title of REQ-1 will not be shown any more, and neither will its history. Its 2 links go with it. The items at the other ends stay. "
            + "It cannot be brought back.",
            Text(page.Find("dialog p")));
        await Items.DidNotReceiveWithAnyArgs().RemoveAsync(default!, default, default, default);
        var sending = page.Find("dialog form").SubmitAsync();
        await page.InvokeAsync(() => removed.SetResult(ApiResult.Success));
        await sending;

        await Items.Received(1).RemoveAsync("SHOP", _req1, 7, Arg.Any<CancellationToken>());
        page.WaitForAssertion(() => Assert.DoesNotContain("REQ-1", page.Markup));
        Assert.Empty(page.FindAll("dialog, .details"));
        Assert.Equal("/projects/SHOP", Address);
        await Reader.Received(2).ReadAsync("SHOP", Arg.Any<CancellationToken>());

        // So that the back button does not lead to an item that is gone.
        Assert.True(((BunitNavigationManager)Services.GetRequiredService<NavigationManager>()).History.First().Options.ReplaceHistoryEntry);
    }

    // Until the project was read again, the item is still in it.
    [Fact]
    public async Task The_details_of_a_removed_item_close_before_the_project_is_read_again()
    {
        var reading = new TaskCompletionSource<ApiResult<ProjectContent>>();
        Items.RemoveAsync(default!, default, default, default).ReturnsForAnyArgs(ApiResult.Success);
        var page = Open(_req1);
        Reader.ReadAsync("SHOP", Arg.Any<CancellationToken>()).Returns(reading.Task);

        var sending = RemoveAsync(page);

        Assert.Empty(page.FindAll("dialog, .details"));
        Assert.Equal("/projects/SHOP", Address);
        await page.InvokeAsync(() => reading.SetResult(_without.Read()));
        await sending;
        Assert.DoesNotContain("REQ-1", page.Markup);
    }

    // AC-77
    [Theory]
    [InlineData("REQ-2", "It has no links.")]
    [InlineData("AC-1", "Its link goes with it. The item at the other end stays.")]
    public void What_goes_with_an_item_is_said_before(string number, string expected)
    {
        _project.Change(number, item => item with { Status = "dropped" });
        var page = Open(SmallProject.IdOf(number));

        Click(page, "Remove");

        Assert.Contains($"its history. {expected} It cannot", Text(page.Find("dialog p")));
    }

    // AC-78
    [Theory]
    [InlineData("draft")]
    [InlineData("approved")]
    public void An_item_that_is_not_obsolete_cannot_be_removed(string status)
    {
        _project.Change("REQ-1", item => item with { Status = status });

        Assert.DoesNotContain("Remove", Texts(Open(_req1), ".details .actions button"));
    }

    // AC-79
    [Fact]
    public async Task An_item_that_another_one_needs_stays_and_the_page_says_why()
    {
        const string Why = "REQ-1 has to stay, because AC-1 needs its link to it.";
        Items.RemoveAsync(default!, default, default, default).ReturnsForAnyArgs((ApiResult)new ApiError(ApiErrorKind.Refused, Why, "item.needed"));
        var page = Open(_req1);

        await RemoveAsync(page);

        Assert.Equal(Why, Text(page.Find("dialog [role=alert]")));
        Click(page, "Cancel");
        Assert.Equal("Title of REQ-1", page.Find(".details h2").TextContent);
        await Reader.Received(1).ReadAsync("SHOP", Arg.Any<CancellationToken>());
    }

    // AC-80
    [Theory]
    [InlineData("item.staleRevision")]
    [InlineData("item.concurrentUpdate")]
    public async Task An_item_that_was_changed_elsewhere_has_to_be_looked_at_again(string code)
    {
        Items.RemoveAsync(default!, default, default, default).ReturnsForAnyArgs((ApiResult)new ApiError(ApiErrorKind.Refused, "Revision 8.", code));
        var page = Open(_req1);
        Click(page, "Remove");
        _project.Change("REQ-1", item => item with { Status = "draft", Revision = 8 });

        await page.Find("dialog form").SubmitAsync();

        Assert.Equal("Not removed: the item was changed elsewhere in the meantime.", Text(page.Find("dialog [role=alert]")));
        Assert.True(page.Find("dialog .danger").HasAttribute("disabled"));
        await page.Find("dialog form").SubmitAsync();
        await Items.ReceivedWithAnyArgs(1).RemoveAsync(default!, default, default, default);

        Click(page, "Look at it again");
        Assert.Empty(page.FindAll("dialog"));
        Assert.Equal("Status: draft ▾", page.Find(".state").TextContent);
        Assert.DoesNotContain("Remove", Texts(page, ".details .actions button"));
    }

    [Fact]
    public async Task An_item_that_somebody_else_has_removed_is_gone_too()
    {
        Items.RemoveAsync(default!, default, default, default).ReturnsForAnyArgs(_ =>
        {
            Gone();
            return new ApiError(ApiErrorKind.NotFound, "There is no such item.", "item.notFound");
        });
        var page = Open(_req1);

        await RemoveAsync(page);

        Assert.DoesNotContain("REQ-1", page.Markup);
        Assert.Equal("/projects/SHOP", Address);
    }

    // REQ-47
    [Theory]
    [InlineData("/items?type=requirement&item=", "/projects/SHOP/items?type=requirement")]
    [InlineData("/review?item=", "/projects/SHOP/review")]
    [InlineData("/review?link=0199a1b2-0000-7000-8000-000000000001&item=", "/projects/SHOP/review")]
    [InlineData("?path=~&item=", "/projects/SHOP?path=~")]
    public async Task The_view_stays_when_its_item_is_removed(string address, string expected)
    {
        var page = OpenProject(_project, $"/projects/SHOP{address}{_req1}");

        await RemoveSuccessfullyAsync(page);

        Assert.Equal(expected.Replace("~", "%7E"), Address.Replace("~", "%7E"));
    }

    // REQ-47
    [Fact]
    public async Task The_history_of_a_removed_item_leads_back_to_the_view_before()
    {
        Histories.ListVersionsAsync(default!, default, default).ReturnsForAnyArgs(NoAnswer);
        Histories.ListStatusChangesAsync(default!, default, default).ReturnsForAnyArgs(NoAnswer);
        var page = OpenProject(_project, $"/projects/SHOP/items?item={_req1}");
        Follow(page, "History");
        Assert.StartsWith("/projects/SHOP/history", Address);

        await RemoveSuccessfullyAsync(page);

        Assert.Equal("/projects/SHOP/items", Address);
    }

    // The back button works while the box is open.
    [Theory]
    [InlineData("Remove")]
    [InlineData("Remove the link to REQ-3")]
    [InlineData("Link an existing item")]
    public async Task A_box_is_only_about_the_item_it_was_opened_for(string button)
    {
        _project.Change("REQ-2", item => item with { Status = "dropped" });
        var page = Open(_req1);
        Click(page, button);
        Assert.Single(page.FindAll("dialog"));

        Go($"/projects/SHOP?item={_req2}");
        Assert.Empty(page.FindAll("dialog"));
        Go($"/projects/SHOP?item={_req1}");
        Assert.Empty(page.FindAll("dialog"));
        await Items.DidNotReceiveWithAnyArgs().RemoveAsync(default!, default, default, default);
    }

    // Nothing that was typed may be lost because of it.
    [Fact]
    public async Task An_item_that_was_removed_while_it_was_edited_is_explained_in_the_form()
    {
        Items.UpdateAsync(default!, default, default, default!, default!, default)
            .ReturnsForAnyArgs((ApiResult)new ApiError(ApiErrorKind.NotFound, "There is no item.", "item.notFound"));
        var page = Open(_req1);
        Click(page, "Edit");
        Type(page, "Title", "Typed");

        await page.Find(".item-form form").SubmitAsync();

        Assert.Equal(
            "This item was removed elsewhere in the meantime, so nothing was stored. What you have typed is still here.",
            Text(page.Find(".item-form [role=alert]")));
        Assert.Equal("Typed", Field(page, "Title").GetAttribute("value"));
    }

    // The review beside the form reads the project again.
    [Fact]
    public async Task A_target_that_was_removed_while_its_criterion_is_written_can_be_taken_out()
    {
        _project.With("~", "REQ-4").Link("derivesFrom", "REQ-4", "REQ-3", suspect: true).Change("REQ-3", item => item with { Status = "approved", Version = 2 });
        Histories.GetVersionAsync(default!, default, default, default).ReturnsForAnyArgs(
            call => new VersionContent(call.ArgAt<int>(2), _project.Read().Find(call.ArgAt<Guid>(1))!.Fields));
        Links.ReviewAsync(default!, default, default, default).ReturnsForAnyArgs(_ =>
        {
            Gone();
            return ApiResult.Success;
        });
        var page = OpenProject(_project, $"/projects/SHOP/review?item={_req1}");
        Click(page, "Add acceptance criterion");
        Assert.Equal(["REQ-1 Title of REQ-1"], Texts(page, ".links li"));

        Click(page, "Still valid");

        Assert.Equal(["An item that was removed in the meantime"], Texts(page, ".links li"));
        Click(page, "Remove the link to the removed item");
        Assert.Empty(page.FindAll(".links li"));
        await Reader.Received(2).ReadAsync("SHOP", Arg.Any<CancellationToken>());
    }

    private IRenderedComponent<Router> Open(Guid item) => OpenProject(_project, $"/projects/SHOP?item={item}");

    // From now on, the project is read without the item.
    private void Gone() => Reader.ReadAsync("SHOP", Arg.Any<CancellationToken>()).Returns(_ => _without.Read());

    private TaskCompletionSource<ApiResult> Removed()
    {
        var answer = new TaskCompletionSource<ApiResult>();
        Items.RemoveAsync(default!, default, default, default).ReturnsForAnyArgs(_ =>
        {
            Gone();
            return answer.Task;
        });
        return answer;
    }

    private static async Task RemoveAsync(IRenderedComponent<Router> page)
    {
        Click(page, "Remove");
        await page.Find("dialog form").SubmitAsync();
    }

    private async Task RemoveSuccessfullyAsync(IRenderedComponent<Router> page)
    {
        var removed = Removed();
        var sending = RemoveAsync(page);
        await page.InvokeAsync(() => removed.SetResult(ApiResult.Success));
        await sending;
        page.WaitForAssertion(() => Assert.Empty(page.FindAll("dialog, .details")));
    }
}
