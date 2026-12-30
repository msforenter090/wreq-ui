using System.Net;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Wreq.Web.Api;
using Wreq.Web.Components;
using static Wreq.Web.Tests.TestData;

namespace Wreq.Web.Tests.Components;

/// <summary>Creating and deleting projects on the start page, through the router, with the API mocked.</summary>
public class ProjectsTests : BunitContext
{
    private readonly IWreqApi _api = Substitute.For<IWreqApi>();
    private readonly Project _wreq = new("WREQ", "wreq", new WorkflowReference("default", 1), DateTime.UnixEpoch);
    private readonly Project _shop = new("SHOP", "Shop", new WorkflowReference("default", 2), DateTime.UnixEpoch);

    public ProjectsTests()
    {
        this.AddSignedInUser();
        Services.AddSingleton(_api);
        _api.GetProjectsAsync(Arg.Any<CancellationToken>()).Returns([_wreq, _shop]);
        _api.GetWorkflowsAsync(Arg.Any<CancellationToken>()).Returns([new WorkflowReference("default", 1), new WorkflowReference("default", 2)]);
        _api.GetWorkflowAsync("SHOP", Arg.Any<CancellationToken>()).Returns(Workflow);
        _api.GetItemsAsync("SHOP", Arg.Any<CancellationToken>()).Returns([]);
        _api.GetLinksAsync("SHOP", Arg.Any<CancellationToken>()).Returns([]);
    }

    // AC-58
    [Fact]
    public async Task A_new_project_gets_the_newest_workflow_version_and_opens_on_its_map()
    {
        _api.CreateProjectAsync(Arg.Any<NewProject>(), Arg.Any<CancellationToken>()).Returns(_shop);
        var page = OpenForm();
        Assert.Equal(["default, version 2"], page.FindAll("#project-workflow option").Select(o => o.TextContent));

        page.Find("#project-name").Input("Shop");
        page.Find("#project-key").Input(" SHOP ");
        page.Find(".page form").Submit();

        await _api.Received(1).CreateProjectAsync(new NewProject("SHOP", "Shop", new WorkflowReference("default", 2)), Arg.Any<CancellationToken>());
        Assert.EndsWith("/projects/SHOP", Services.GetRequiredService<NavigationManager>().Uri, StringComparison.Ordinal);
        Assert.Contains("This project has no items yet.", page.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Of_several_workflows_one_has_to_be_chosen()
    {
        _api.GetWorkflowsAsync(Arg.Any<CancellationToken>()).Returns([new WorkflowReference("default", 1), new WorkflowReference("other", 3)]);
        _api.CreateProjectAsync(Arg.Any<NewProject>(), Arg.Any<CancellationToken>()).ThrowsAsync(Refused("workflowName", "Required."));
        var page = OpenForm();
        Assert.Equal(["Choose one", "default, version 1", "other, version 3"], page.FindAll("#project-workflow option").Select(o => o.TextContent));

        page.Find(".page form").Submit();
        await _api.Received(1).CreateProjectAsync(new NewProject("", "", null), Arg.Any<CancellationToken>());
        Assert.Equal("Required.", page.Find("#project-workflowName-errors").TextContent.Trim());

        page.Find("#project-workflow").Change("other");
        page.Find(".page form").Submit();
        await _api.Received(1).CreateProjectAsync(new NewProject("", "", new WorkflowReference("other", 3)), Arg.Any<CancellationToken>());
    }

    // AC-59
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_refused_key_is_explained_at_the_key_and_the_typed_text_stays(bool taken)
    {
        _api.CreateProjectAsync(Arg.Any<NewProject>(), Arg.Any<CancellationToken>()).ThrowsAsync(taken
            ? new WreqApiException("No good.", HttpStatusCode.Conflict) { Code = "project.keyTaken" }
            : Refused("key", "No good."));
        var page = OpenForm();

        page.Find("#project-name").Input("Shop");
        page.Find("#project-key").Input("shop");
        page.Find(".page form").Submit();

        Assert.Equal("No good.", page.Find("#project-key-errors").TextContent.Trim());
        Assert.Equal("project-key-errors", page.Find("#project-key").GetAttribute("aria-describedby"));
        Assert.Single(page.FindAll("[role=alert]"));
        Assert.Equal(("Shop", "shop"), (page.Find("#project-name").GetAttribute("value"), page.Find("#project-key").GetAttribute("value")));
    }

    [Fact]
    public void Another_failure_is_shown_and_can_be_tried_again()
    {
        _api.CreateProjectAsync(Arg.Any<NewProject>(), Arg.Any<CancellationToken>()).ThrowsAsync(new WreqApiException("Cannot reach the wreq API."));
        var page = OpenForm();

        page.Find(".page form").Submit();

        Assert.Equal("Not created. Cannot reach the wreq API.", page.Find("[role=alert]").TextContent);
        Assert.False(page.Find(".page form [type=submit]").HasAttribute("disabled"));
    }

    // AC-60
    [Fact]
    public async Task Without_a_workflow_no_project_can_be_created()
    {
        _api.GetWorkflowsAsync(Arg.Any<CancellationToken>()).Returns([]);
        var page = OpenForm();

        Assert.Contains("seed-workflow", page.Find(".page form").TextContent, StringComparison.Ordinal);
        Assert.Empty(page.FindAll(".page form [type=submit]"));

        page.Find(".page form").Submit();
        await _api.DidNotReceive().CreateProjectAsync(Arg.Any<NewProject>(), Arg.Any<CancellationToken>());
    }

    // AC-61
    [Fact]
    public async Task A_project_is_deleted_after_its_key_was_typed()
    {
        var page = OpenDeletion();
        _api.GetProjectsAsync(Arg.Any<CancellationToken>()).Returns([_wreq]);

        page.Find("#delete-key").Input("SHOP");
        page.Find(".page form").Submit();

        await _api.Received(1).DeleteProjectAsync("SHOP", Arg.Any<CancellationToken>());
        Assert.Equal(["wreq"], page.FindAll(".projects strong").Select(e => e.TextContent));
        Assert.Equal("Shop is deleted.", page.Find("[role=status]").TextContent);
    }

    // AC-62
    [Theory]
    [InlineData("")]
    [InlineData("WREQ")]
    [InlineData("shop")]
    public async Task A_project_is_not_deleted_without_its_key(string typed)
    {
        var page = OpenDeletion();

        page.Find("#delete-key").Input(typed);

        Assert.True(page.Find(".page form [type=submit]").HasAttribute("disabled"));
        page.Find(".page form").Submit();
        await _api.DidNotReceive().DeleteProjectAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void A_project_that_someone_else_deleted_just_disappears()
    {
        _api.DeleteProjectAsync("SHOP", Arg.Any<CancellationToken>()).ThrowsAsync(new WreqApiException("No.", HttpStatusCode.NotFound));
        var page = OpenDeletion();
        _api.GetProjectsAsync(Arg.Any<CancellationToken>()).Returns([_wreq]);

        page.Find("#delete-key").Input("SHOP");
        page.Find(".page form").Submit();

        Assert.Empty(page.FindAll("[role=alert]"));
        Assert.Single(page.FindAll(".projects li"));
    }

    [Fact]
    public async Task A_failed_deletion_says_so_and_keeps_the_project()
    {
        _api.DeleteProjectAsync("SHOP", Arg.Any<CancellationToken>()).ThrowsAsync(new WreqApiException("Cannot reach the wreq API."));
        var page = OpenDeletion();

        page.Find("#delete-key").Input("SHOP");
        page.Find(".page form").Submit();

        Assert.Equal("Not deleted. Cannot reach the wreq API.", page.Find("[role=alert]").TextContent);
        Assert.Equal(2, page.FindAll(".projects li").Count);
        await _api.Received(1).GetProjectsAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Only_one_form_is_open_at_a_time()
    {
        var page = OpenDeletion();
        Click(page, "New project");
        Assert.Equal("New project", Assert.Single(page.FindAll(".page form")).GetAttribute("aria-label"));

        page.Find("[aria-label='Delete wreq']").Click();
        Assert.Equal("Delete wreq", Assert.Single(page.FindAll(".page form")).GetAttribute("aria-label"));

        Click(page, "Keep it");
        Assert.Empty(page.FindAll(".page form"));
    }

    private static WreqApiException Refused(string place, string message) =>
        new("The project is not valid.", HttpStatusCode.BadRequest) { Code = "project.invalid", Errors = new Dictionary<string, string[]> { [place] = [message] } };

    private static void Click(IRenderedComponent<Routes> page, string text) => page.FindAll("button").Single(b => b.TextContent.Trim() == text).Click();

    private IRenderedComponent<Routes> OpenForm()
    {
        var page = Render<Routes>();
        Click(page, "New project");
        return page;
    }

    private IRenderedComponent<Routes> OpenDeletion()
    {
        var page = Render<Routes>();
        page.Find("[aria-label='Delete Shop']").Click();
        return page;
    }
}
