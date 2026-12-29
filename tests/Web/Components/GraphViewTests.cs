using System.Text.Json;
using Bunit;
using Bunit.JSInterop;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Wreq.Web.Api;
using Wreq.Web.Components.Shared;
using Wreq.Web.Graph;
using static Wreq.Web.Tests.TestData;

namespace Wreq.Web.Tests.Components;

public class GraphViewTests : BunitContext
{
    private readonly Item _requirement = Item("requirement", "Search items");
    private readonly Item _criterion = Item("acceptanceCriterion", "By path");
    private readonly ProjectData _data;
    private readonly BunitJSModuleInterop _module;
    private readonly BunitJSModuleInterop _graph;
    private readonly List<Guid?> _selected = [];
    private readonly List<bool?> _turning = [];

    public GraphViewTests()
    {
        _data = Data([_requirement, _criterion], Link("verifies", _criterion, _requirement));
        _module = JSInterop.SetupModule("./Components/Shared/GraphView.razor.js");
        _module.Setup<bool>("prefersNoMotion").SetResult(false);
        _graph = _module.SetupModule("create", _ => true);
        _graph.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void The_project_is_sent_once_and_only_changes_after_that()
    {
        var view = Open();
        var create = Assert.Single(_module.Invocations["create"]);
        Assert.Equal(4, Assert.IsType<GraphData>(create.Arguments[3]).Nodes.Count);
        Assert.Equal("""{"selected":null,"lit":null}""", JsonSerializer.Serialize(create.Arguments[4]));
        Assert.Contains("Large dots: Requirement. Small dots: Acceptance criterion.", view.Markup, StringComparison.Ordinal);

        view.Render(p => p.Add(v => v.Search, "path"));
        view.Render(p => p.Add(v => v.Search, "path")); // nothing changed
        var show = Assert.Single(_graph.Invocations["show"]);
        Assert.Equal($$"""{"selected":null,"lit":["{{_criterion.Id}}"]}""", JsonSerializer.Serialize(show.Arguments[0]));

        view.Render(p => p.Add(v => v.Data, Data([_requirement])));
        Assert.Equal(3, Assert.IsType<GraphData>(Assert.Single(_graph.Invocations["load"]).Arguments[0]).Nodes.Count);
        Assert.Single(_module.Invocations["create"]);
        Assert.Single(_graph.Invocations["show"]);
    }

    [Fact]
    public async Task A_clicked_dot_is_selected_and_the_whole_tree_selects_nothing()
    {
        var view = Open();

        await view.Instance.SelectAsync(_criterion.Id);
        view.Find(".tools .link").Click();

        Assert.Equal([_criterion.Id, null], _selected);
        Assert.Single(_graph.Invocations["showAll"]);
    }

    [Fact]
    public void Turning_can_be_stopped()
    {
        var view = Open();
        Assert.Equal(true, _module.Invocations["create"][0].Arguments[5]);

        view.Find(".tools .button").Click();

        Assert.Equal(false, Assert.Single(_graph.Invocations["turn"]).Arguments[0]);
        Assert.Equal("Turn", view.Find(".tools .button").TextContent);
        Assert.Equal([false], _turning);
    }

    [Fact]
    public void What_the_user_chose_about_turning_is_kept()
    {
        var view = Render<GraphView>(p => p.Add(v => v.Data, _data).Add(v => v.Turning, false));

        Assert.Equal(false, _module.Invocations["create"][0].Arguments[5]);
        Assert.Equal("Turn", view.Find(".tools .button").TextContent);
    }

    [Fact]
    public void Without_webgl_the_page_says_so()
    {
        _module.Setup<bool>("prefersNoMotion").SetException(new JSException("no WebGL"));

        var view = Open();

        Assert.Contains("needs a browser with WebGL", view.Find("[role=alert]").TextContent, StringComparison.Ordinal);
        Assert.True(view.Find(".tools .link").HasAttribute("disabled"));
    }

    [Fact]
    public async Task Leaving_the_view_stops_the_drawing()
    {
        Open();

        await DisposeComponentsAsync();

        Assert.Single(_graph.Invocations["dispose"]);
    }

    private IRenderedComponent<GraphView> Open() => Render<GraphView>(p => p
        .Add(v => v.Data, _data)
        .Add(v => v.OnSelect, EventCallback.Factory.Create<Guid?>(this, _selected.Add))
        .Add(v => v.TurningChanged, EventCallback.Factory.Create<bool?>(this, _turning.Add)));
}
