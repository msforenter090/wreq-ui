using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using NSubstitute;
using Wreq.Web.Api;
using Wreq.Web.Graph;

namespace Wreq.Web.Tests.Pages;

/// <summary>What the 3D view asks its script for. What the script draws can only be seen in a browser.</summary>
public sealed class GraphViewTests : PageTest
{
    private const string Library = "./lib/3d-force-graph/3d-force-graph.min.js";
    private const string Script = "./Components/Pages/GraphView.razor.js";

    private static readonly Guid _req1 = SmallProject.IdOf("REQ-1");
    private static readonly Guid _ac1 = SmallProject.IdOf("AC-1");

    private readonly SmallProject _project = new SmallProject().With("~/a", "REQ-1", "REQ-2", "AC-1").Link("verifies", "AC-1", "REQ-1");
    private readonly BunitJSModuleInterop _script;

    public GraphViewTests()
    {
        _script = JSInterop.SetupModule(Script);
        _script.Mode = JSRuntimeMode.Loose;
        _script.Setup<bool>("start", _ => true).SetResult(true);
    }

    [Fact]
    public void The_library_is_loaded_before_the_tree_is_drawn_and_only_in_this_view()
    {
        var page = OpenProject(_project, "/projects/SHOP");
        Assert.Empty(JSInterop.Invocations["import"]);

        Follow(page, "3D", ".tabs");

        Assert.Equal("/projects/SHOP/3d", Address);
        Assert.Equal([Library, Script], JSInterop.Invocations["import"].Select(call => call.Arguments[0]));
        Assert.Equal(["start", "draw", "show"], _script.Invocations.Select(call => call.Identifier));
        var dots = Assert.IsAssignableFrom<IReadOnlyList<GraphDot>>(_script.Invocations["draw"].Single().Arguments[0]);
        Assert.Equal(["Web shop", "~/a", "REQ-1 Title of REQ-1", "REQ-2 Title of REQ-2", "AC-1 Title of AC-1"], dots.Select(dot => dot.Name));
        Assert.Equal(4, Assert.IsAssignableFrom<IReadOnlyList<GraphLine>>(_script.Invocations["draw"].Single().Arguments[1]).Count);
        Assert.Null(Bright());

        // The project and its paths have labels. Those of the items appear at the pointer.
        Assert.Equal(["Web shop", "~/a"], Texts(page, ".dot-label"));
    }

    // AC-16, AC-17
    [Fact]
    public async Task A_click_on_a_dot_shows_its_details_and_the_item_stays_selected_in_the_other_views()
    {
        var page = OpenProject(_project, "/projects/SHOP/3d");

        await ClickDotAsync(page, _ac1);

        Assert.Equal($"/projects/SHOP/3d?item={_ac1}", Address);
        Assert.Equal("Title of AC-1", page.Find(".details h2").TextContent);
        Assert.Equal([_ac1, _req1], Bright()!);
        Assert.Equal(_ac1, _script.Invocations["show"][^1].Arguments[1]);
        Assert.Equal(["Web shop", "~/a", "AC-1 Title of AC-1"], Texts(page, ".dot-label"));
        Assert.Single(_script.Invocations["draw"]);

        // The same dot again is no new page for the back button.
        var visited = (BunitNavigationManager)Services.GetRequiredService<NavigationManager>();
        var before = visited.History.Count;
        await ClickDotAsync(page, _ac1);
        Assert.Equal(before, visited.History.Count);

        Follow(page, "Map", ".tabs");
        Assert.Equal("AC-1", page.Find(".map [aria-pressed=true] code").TextContent);
        Follow(page, "Items", ".tabs");
        Assert.Equal("Title of AC-1", Text(page.Find(".listing [aria-current=true]")));
    }

    // AC-75
    [Fact]
    public async Task A_search_dims_everything_that_was_not_found()
    {
        var page = OpenProject(_project, "/projects/SHOP/3d");

        await SearchAsync(page, "req-2");
        Assert.Equal([SmallProject.IdOf("REQ-2")], Bright()!);

        await SearchAsync(page, "nothing has these words");
        Assert.Empty(Bright()!);

        await SearchAsync(page, "");
        Assert.Null(Bright());
        Assert.Single(_script.Invocations["draw"]);
    }

    // AC-18, AC-19
    [Fact]
    public void The_computer_decides_whether_the_tree_turns_until_the_user_does()
    {
        var page = OpenProject(_project, "/projects/SHOP/3d");
        Follow(page, "Map", ".tabs");
        Follow(page, "3D", ".tabs");
        Assert.Null(Choice());

        Click(page, "Stop turning");
        Assert.Equal(false, _script.Invocations["turn"].Single().Arguments[0]);

        _script.Setup<bool>("start", _ => true).SetResult(false);
        Follow(page, "Map", ".tabs");
        Follow(page, "3D", ".tabs");
        Assert.Equal(false, Choice());

        Click(page, "Turn");
        Assert.Equal(true, _script.Invocations["turn"][^1].Arguments[0]);
        Assert.Contains("Stop turning", Texts(page, ".bar button"));
        Follow(page, "Map", ".tabs");
        Follow(page, "3D", ".tabs");
        Assert.Equal(true, Choice());

        bool? Choice() => (bool?)_script.Invocations["start"][^1].Arguments[2];
    }

    [Fact]
    public void A_click_on_a_path_moves_closer_to_it()
    {
        var page = OpenProject(_project, "/projects/SHOP/3d");

        Click(page, "~/a");

        Assert.Equal("~/a", _script.Invocations["moveTo"].Single().Arguments[0]);
        Assert.Equal("/projects/SHOP/3d", Address);
    }

    // After a change, the project is read again. The tree only has to be made again when it is another one.
    [Fact]
    public async Task The_tree_stays_as_it_is_when_only_a_status_has_changed()
    {
        Items.ChangeStatusAsync("SHOP", _req1, 1, "approved", Arg.Any<CancellationToken>()).Returns(ApiResult.Success);
        var page = OpenProject(_project, $"/projects/SHOP/3d?item={_req1}");

        _project.Change("REQ-1", item => item with { Status = "approved", Revision = 2 });
        await page.FindAll("#statuses button").Single(status => status.TextContent == "approved").ClickAsync();
        page.WaitForAssertion(() => Assert.Contains("Status: approved", Text(page.Find(".details"))));
        Assert.Single(_script.Invocations["draw"]);

        _project.With("~/b", "REQ-3").Change("REQ-1", item => item with { Status = "draft", Revision = 3 });
        Items.ChangeStatusAsync("SHOP", _req1, 2, "draft", Arg.Any<CancellationToken>()).Returns(ApiResult.Success);
        await page.Find("#statuses button").ClickAsync();
        page.WaitForAssertion(() => Assert.Equal(2, _script.Invocations["draw"].Count));
        Assert.Equal(["Web shop", "~/a", "~/b", "REQ-1 Title of REQ-1"], Texts(page, ".dot-label"));
        Assert.Equal(3, _script.Invocations["show"].Count);
    }

    // AC-20
    [Fact]
    public void Without_WebGL_the_page_says_so_and_everything_else_works()
    {
        _script.Setup<bool>("start", _ => true).SetException(new JSException("Error creating WebGL context."));

        var page = OpenProject(_project, $"/projects/SHOP/3d?item={_req1}&q=title");

        Assert.Equal(
            "The 3D view could not start. It needs a browser with WebGL. The Map and Items views show the same items.", Text(page.Find("[role=alert]")));
        Assert.Empty(page.FindAll(".graph"));
        Assert.DoesNotContain("turning", Text(page.Find(".bar")), StringComparison.Ordinal);
        Assert.Empty(_script.Invocations["draw"]);
        Assert.Equal("Title of REQ-1", page.Find(".details h2").TextContent);

        Follow(page, "Items", "[role=alert]");
        Assert.Equal($"/projects/SHOP/items?q=title&item={_req1}", Address);
        Assert.Equal(3, page.FindAll(".listing tbody tr").Count);
    }

    [Fact]
    public void An_error_after_the_start_does_not_end_the_page_either()
    {
        _script.SetupVoid("draw", _ => true).SetException(new JSException("Something else."));

        var page = OpenProject(_project, "/projects/SHOP/3d");

        Assert.StartsWith("The 3D view could not start.", Text(page.Find("[role=alert]")), StringComparison.Ordinal);
        Assert.DoesNotContain("turning", Text(page.Find(".bar")), StringComparison.Ordinal);
        Follow(page, "Map", ".tabs");
        Assert.NotEmpty(page.FindAll(".map .band"));
    }

    [Fact]
    public void Leaving_the_view_ends_what_the_script_does()
    {
        var page = OpenProject(_project, "/projects/SHOP/3d");
        Assert.Empty(_script.Invocations["stop"]);

        Follow(page, "Items", ".tabs");

        page.WaitForAssertion(() => Assert.Single(_script.Invocations["stop"]));
    }

    [Fact]
    public void Who_leaves_while_the_library_is_loading_starts_nothing()
    {
        var library = JSInterop.SetupVoid("import", Library);
        var page = OpenProject(_project, "/projects/SHOP/3d");

        Follow(page, "Items", ".tabs");
        library.SetVoidResult();

        page.WaitForAssertion(() => Assert.Equal(2, JSInterop.Invocations["import"].Count));
        Assert.Empty(_script.Invocations["start"]);
        Assert.Empty(_script.Invocations["stop"]);
    }

    private static Task ClickDotAsync(IRenderedComponent<Router> page, Guid item) =>
        page.InvokeAsync(() => page.FindComponent<Components.Pages.GraphView>().Instance.SelectAsync(item));

    private IReadOnlyList<Guid>? Bright() => (IReadOnlyList<Guid>?)_script.Invocations["show"][^1].Arguments[0];
}
