using Bunit;
using Microsoft.AspNetCore.Components.Routing;
using NSubstitute;
using Wreq.Web.Api;

namespace Wreq.Web.Tests.Pages;

public sealed class ItemLinksTests : PageTest
{
    private static readonly Guid _req1 = SmallProject.IdOf("REQ-1");
    private static readonly Guid _req2 = SmallProject.IdOf("REQ-2");
    private static readonly Guid _ac1 = SmallProject.IdOf("AC-1");

    private readonly SmallProject _project = new SmallProject().With("~", "REQ-1", "REQ-2", "REQ-3", "AC-1")
        .Link("verifies", "AC-1", "REQ-1").Link("derivesFrom", "REQ-3", "REQ-1");

    // AC-35
    [Fact]
    public async Task An_existing_item_is_linked_by_a_click()
    {
        Links.CreateAsync(default!, default!, default, default, default).ReturnsForAnyArgs(_ =>
        {
            _project.Link("derivesFrom", "REQ-1", "REQ-2");
            return ApiResult.Success;
        });
        var page = Open(_req1);

        Click(page, "Link an existing item");
        Assert.Equal(["Derived from …", "… verifies this", "… implements this", "… derives from this"], Texts(page, "dialog option"));
        page.Find("dialog [type=search]").Input("title req-2");
        Click(page, "REQ-2 Title of REQ-2");

        await Links.Received(1).CreateAsync("SHOP", "derivesFrom", _req1, _req2, Arg.Any<CancellationToken>());
        Assert.Empty(page.FindAll("dialog"));
        Assert.Equal(["Derived from", "Verifies this", "Derived from this"], Texts(page, ".details h3"));
        Follow(page, "REQ-2 Title of REQ-2");
        Assert.Equal(["Derived from this"], Texts(page, ".details h3"));
    }

    [Fact]
    public async Task In_the_other_direction_the_other_item_is_the_start()
    {
        Links.CreateAsync(default!, default!, default, default, default).ReturnsForAnyArgs(ApiResult.Success);
        var page = Open(_req1);
        Click(page, "Link an existing item");

        page.Find("dialog select").Change("3");
        page.Find("dialog [type=search]").Input("title");

        // Not the item itself, and not REQ-3, which is derived from it already.
        Assert.Equal(["REQ-2 Title of REQ-2"], Texts(page, "dialog li"));
        Click(page, "REQ-2 Title of REQ-2");
        await Links.Received(1).CreateAsync("SHOP", "derivesFrom", _req2, _req1, Arg.Any<CancellationToken>());
    }

    [Fact]
    public void A_link_that_is_refused_is_explained_in_the_box()
    {
        Links.CreateAsync(default!, default!, default, default, default).ReturnsForAnyArgs(
            (ApiResult)new ApiError(ApiErrorKind.Refused, "The link is not valid.", "link.exists", new Dictionary<string, string[]> { ["to"] = ["There is one."] }));
        var page = Open(_req1);
        Click(page, "Link an existing item");
        page.Find("dialog [type=search]").Input("req-2");

        Click(page, "REQ-2 Title of REQ-2");

        Assert.Equal("The link is not valid. There is one.", Text(page.Find("dialog [role=alert]")));
    }

    // REQ-25
    [Fact]
    public void At_most_six_items_are_offered()
    {
        _project.With("~", [.. Enumerable.Range(4, 6).Select(number => $"REQ-{number}")]);
        var page = Open(_ac1);
        Click(page, "Link an existing item");

        page.Find("dialog [type=search]").Input("title");
        Assert.Equal(6, page.FindAll("dialog li").Count);
        Assert.Equal("6 of 8. More words find fewer.", page.Find("dialog [role=status]").TextContent);

        page.Find("dialog [type=search]").Input("nothing");
        Assert.Equal("There is no other requirement with these words.", page.Find("dialog [role=status]").TextContent);
    }

    [Fact]
    public void Without_link_types_there_is_nothing_to_add()
    {
        _project.With("~", "ADR-1");

        Assert.Empty(Open(SmallProject.IdOf("ADR-1")).FindAll(".add"));
    }

    // REQ-25
    [Fact]
    public async Task A_link_is_removed_after_a_question()
    {
        var link = _project.Read().Links.Single(link => link.Type == "derivesFrom").Id;
        Links.RemoveAsync(default!, default, default).ReturnsForAnyArgs(ApiResult.Success);
        var page = Open(_req1);

        Click(page, "Remove the link to REQ-3");
        Assert.Equal("REQ-3 derives from REQ-1 will not be said any more. Both items stay.", Text(page.Find("dialog p")));
        await Links.DidNotReceiveWithAnyArgs().RemoveAsync(default!, default, default);
        await page.Find("dialog form").SubmitAsync();

        await Links.Received(1).RemoveAsync("SHOP", link, Arg.Any<CancellationToken>());
        Assert.Empty(page.FindAll("dialog"));
        await Reader.Received(2).ReadAsync("SHOP", Arg.Any<CancellationToken>());
    }

    // AC-36
    [Fact]
    public async Task The_last_link_that_is_needed_stays()
    {
        Links.RemoveAsync(default!, default, default).ReturnsForAnyArgs((ApiResult)new ApiError(ApiErrorKind.Refused, "The link is required.", "link.required"));
        var page = Open(_ac1);

        Click(page, "Remove the link to REQ-1");
        await page.Find("dialog form").SubmitAsync();

        Assert.Equal(
            "Not removed: this is the last link that says what the acceptance criterion verifies, and it needs one. Add another one first.",
            Text(page.Find("dialog [role=alert]")));
        Assert.Equal(["REQ-1 Title of REQ-1"], Texts(page, ".details li"));
    }

    [Fact]
    public async Task A_link_that_somebody_else_has_removed_is_gone_too()
    {
        Links.RemoveAsync(default!, default, default).ReturnsForAnyArgs((ApiResult)new ApiError(ApiErrorKind.NotFound, "There is no such link.", "link.notFound"));
        var page = Open(_ac1);

        Click(page, "Remove the link to REQ-1");
        await page.Find("dialog form").SubmitAsync();

        Assert.Empty(page.FindAll("dialog"));
        await Reader.Received(2).ReadAsync("SHOP", Arg.Any<CancellationToken>());
    }

    private IRenderedComponent<Router> Open(Guid item) => OpenProject(_project, $"/projects/SHOP?item={item}");
}
