using Bunit;
using NSubstitute;
using Wreq.Web.Api;
using Wreq.Web.Components.Pages;

namespace Wreq.Web.Tests.Pages;

public sealed class ProjectsPageTests : PageTest
{
    private static readonly Project _wreq = new("WREQ", "Requirements of wreq", new WorkflowRef("wreq", 1));
    private static readonly Project _shop = new("SHOP", "Web shop", new WorkflowRef("wreq", 2));

    // AC-1
    [Fact]
    public void Each_project_has_its_name_key_and_workflow()
    {
        Listed(_wreq);

        var page = Render<ProjectsPage>();

        Assert.Equal("Requirements of wreq", page.Find("tbody a[href='/projects/WREQ']").TextContent);
        Assert.Equal(["Requirements of wreq", "WREQ", "wreq version 1", "Delete"], page.FindAll("tbody td").Select(cell => cell.TextContent.Trim()));
    }

    // AC-2
    [Fact]
    public void Without_projects_it_offers_to_create_one()
    {
        Listed();
        Workflows(new WorkflowRef("wreq", 1));

        var page = Render<ProjectsPage>();
        Assert.Contains("There are no projects yet.", page.Markup);
        Click(page, "Create a project");

        Assert.Equal("New project", page.Find("dialog h2").TextContent);
    }

    // AC-58
    [Fact]
    public async Task A_new_project_gets_the_version_that_was_shown_and_opens()
    {
        Listed(_wreq);
        Workflows(new("small", 1), new("wreq", 1), new("wreq", 2), new("small", 3), new("small", 2));
        Projects.CreateAsync("SHOP", "Web shop", new WorkflowRef("wreq", 2), Arg.Any<CancellationToken>()).Returns(_shop);

        var page = Render<ProjectsPage>();
        Click(page, "New project");
        Assert.Equal(["small version 3", "wreq version 2"], page.FindAll("option").Select(option => option.TextContent));
        Type(page, "Name", "Web shop");
        Type(page, "Key", "SHOP");
        Field(page, "Workflow").Change("wreq version 2");
        await page.Find("form").SubmitAsync();

        Assert.Equal("/projects/SHOP", Address);
        await Projects.Received(1).CreateAsync("SHOP", "Web shop", new WorkflowRef("wreq", 2), Arg.Any<CancellationToken>());
    }

    // AC-59
    [Fact]
    public async Task What_is_refused_is_explained_at_the_field_and_the_text_stays()
    {
        Listed(_wreq);
        Workflows(new WorkflowRef("wreq", 1));
        Projects.CreateAsync(default!, default!, default!, default).ReturnsForAnyArgs(new ApiError(
            ApiErrorKind.Refused,
            "The project was not created.",
            Fields: new Dictionary<string, string[]> { ["key"] = ["Taken."], ["workflow.version"] = ["Gone."], ["color"] = ["Unknown."] }));

        var page = Render<ProjectsPage>();
        Click(page, "New project");
        Type(page, "Name", "Web shop");
        Type(page, "Key", "WREQ");
        await page.Find("form").SubmitAsync();

        Assert.StartsWith("Taken.", NoteAt(page, "Key").Trim());
        Assert.StartsWith("Gone.", NoteAt(page, "Workflow").Trim());
        Assert.Equal("true", Field(page, "Key").GetAttribute("aria-invalid"));
        Assert.Null(Field(page, "Name").GetAttribute("aria-invalid"));
        Assert.Equal(["The project was not created.", "color: Unknown."], page.FindAll("[role=alert] p").Select(p => p.TextContent));
        Assert.Equal(("Web shop", "WREQ"), (Field(page, "Name").GetAttribute("value"), Field(page, "Key").GetAttribute("value")));
        Assert.Equal("/", Address);
    }

    // AC-60
    [Fact]
    public void Without_a_workflow_it_says_how_to_load_one()
    {
        Listed();
        Workflows();

        var page = Render<ProjectsPage>();
        Click(page, "Create a project");

        Assert.Contains("seed-workflow", page.Find("dialog pre").TextContent);
        Assert.Empty(page.FindAll("form"));
        Click(page, "Close");
        Assert.Empty(page.FindAll("dialog"));
    }

    // AC-61
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_project_is_deleted_after_its_key_was_typed(bool isStillThere)
    {
        Listed(_wreq, _shop);
        Projects.DeleteAsync("SHOP", Arg.Any<CancellationToken>())
            .Returns(isStillThere ? ApiResult.Success : new ApiError(ApiErrorKind.NotFound, "Project 'SHOP' does not exist."));

        var page = Render<ProjectsPage>();
        Click(page, "Delete Web shop");
        Assert.Contains("Nothing can bring them back.", page.Find("dialog").TextContent);
        Type(page, "Type SHOP to delete it", "SHOP");
        Listed(_wreq);
        await page.Find("form").SubmitAsync();

        await Projects.Received(1).DeleteAsync("SHOP", Arg.Any<CancellationToken>());
        Assert.Empty(page.FindAll("dialog"));
        Assert.Equal("WREQ", Assert.Single(page.FindAll("tbody code")).TextContent);
    }

    // AC-62
    [Theory]
    [InlineData("WREQ")]
    [InlineData("shop")]
    [InlineData("")]
    public async Task A_project_is_not_deleted_without_its_key(string typed)
    {
        Listed(_wreq, _shop);

        var page = Render<ProjectsPage>();
        Click(page, "Delete Web shop");
        Type(page, "Type SHOP to delete it", typed);

        Assert.True(page.Find("dialog button[type=submit]").HasAttribute("disabled"));
        await page.Find("form").SubmitAsync();
        await Projects.DidNotReceiveWithAnyArgs().DeleteAsync(default!, default);
    }

    [Fact]
    public async Task What_cannot_be_deleted_stays()
    {
        Listed(_shop);
        Projects.DeleteAsync("SHOP", Arg.Any<CancellationToken>()).Returns(NoAnswer);

        var page = Render<ProjectsPage>();
        Click(page, "Delete Web shop");
        Type(page, "Type SHOP to delete it", "SHOP");
        await page.Find("form").SubmitAsync();

        Assert.Contains(NoAnswer.Message, page.Find("dialog [role=alert]").TextContent);
        await Projects.Received(1).ListAsync(Arg.Any<CancellationToken>());
    }

    // AC-42
    [Fact]
    public async Task When_the_API_does_not_answer_it_can_be_tried_again()
    {
        Projects.ListAsync(Arg.Any<CancellationToken>()).Returns(NoAnswer);
        var page = Render<ProjectsPage>();
        Assert.Contains(NoAnswer.Message, page.Find("[role=alert]").TextContent);

        Listed(_wreq);
        await page.Find("[role=alert] button").ClickAsync();

        Assert.Empty(page.FindAll("[role=alert]"));
        Assert.Single(page.FindAll("tbody tr"));
    }

    [Fact]
    public void A_project_that_does_not_exist_is_not_tried_again()
    {
        Projects.GetAsync("NONE", Arg.Any<CancellationToken>()).Returns(new ApiError(ApiErrorKind.NotFound, "Project 'NONE' does not exist."));

        var page = Render<ProjectPage>(parameters => parameters.Add(p => p.Key, "NONE"));

        Assert.Contains("Project 'NONE' does not exist.", page.Find("[role=alert]").TextContent);
        Assert.Empty(page.FindAll("button"));
    }

    private void Listed(params Project[] projects) =>
        Projects.ListAsync(Arg.Any<CancellationToken>()).Returns(ApiResult.Of<IReadOnlyList<Project>>(projects));

    private void Workflows(params WorkflowRef[] workflows) =>
        Projects.ListWorkflowsAsync(Arg.Any<CancellationToken>()).Returns(ApiResult.Of<IReadOnlyList<WorkflowRef>>(workflows));
}
