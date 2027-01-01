using NSubstitute;
using Wreq.Web.Api;
using Wreq.Web.Projects;

namespace Wreq.Web.Tests.Projects;

public sealed class ProjectReaderTests
{
    private static readonly ApiError _failure = new(ApiErrorKind.NoAnswer, "wreq cannot be reached.");
    private static readonly Project _project = new("SHOP", "Web shop", new WorkflowRef("wreq", 1));

    private readonly IProjectApi _projects = Substitute.For<IProjectApi>();
    private readonly IItemApi _items = Substitute.For<IItemApi>();
    private readonly ILinkApi _links = Substitute.For<ILinkApi>();
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    public ProjectReaderTests()
    {
        _projects.GetAsync("SHOP", _ct).Returns(_project);
        _projects.GetWorkflowAsync("SHOP", _ct).Returns(SmallProject.Usual);
        _items.ListAsync("SHOP", _ct).Returns(ApiResult.Of<IReadOnlyList<Item>>([ItemOf("AC-1", "acceptanceCriterion"), ItemOf("REQ-1", "requirement")]));
        _links.ListAsync("SHOP", _ct).Returns(ApiResult.Of<IReadOnlyList<Link>>([LinkOf("AC-1", "REQ-1"), LinkOf("AC-2", "REQ-1"), LinkOf("AC-1", "REQ-2")]));
    }

    [Fact]
    public async Task Everything_is_read_once_and_put_in_the_order_of_the_workflow()
    {
        var content = (await ReadAsync()).Value;

        Assert.Equal((_project, SmallProject.Usual), (content.Project, content.Workflow));
        Assert.Equal(["REQ-1", "AC-1"], content.Items.Select(item => item.Number));
        await _projects.Received(1).GetAsync("SHOP", _ct);
        await _projects.Received(1).GetWorkflowAsync("SHOP", _ct);
        await _items.Received(1).ListAsync("SHOP", _ct);
        await _links.Received(1).ListAsync("SHOP", _ct);
    }

    // Somebody else can add an item while the page reads.
    [Fact]
    public async Task A_link_of_an_item_that_came_later_is_left_out()
    {
        var content = (await ReadAsync()).Value;

        var link = Assert.Single(content.Links);
        Assert.Equal(link, Assert.Single(content.LinksFrom(content[SmallProject.IdOf("AC-1")])));
        Assert.Equal(link, Assert.Single(content.LinksTo(content[SmallProject.IdOf("REQ-1")])));
    }

    [Fact]
    public async Task Links_are_read_after_the_items()
    {
        var items = new TaskCompletionSource<ApiResult<IReadOnlyList<Item>>>();
        _items.ListAsync("SHOP", _ct).Returns(items.Task);

        var reading = ReadAsync();
        await _links.DidNotReceiveWithAnyArgs().ListAsync(default!, default);
        items.SetResult(ApiResult.Of<IReadOnlyList<Item>>([]));

        Assert.True((await reading).IsSuccess);
        await _links.Received(1).ListAsync("SHOP", _ct);
    }

    [Fact]
    public async Task What_fails_is_the_answer()
    {
        _links.ListAsync("SHOP", _ct).Returns(_failure);
        Assert.Equal(_failure, (await ReadAsync()).Error);

        _items.ListAsync("SHOP", _ct).Returns(new ApiError(ApiErrorKind.NoAnswer, "items"));
        Assert.Equal("items", (await ReadAsync()).Error!.Message);

        _projects.GetWorkflowAsync("SHOP", _ct).Returns(new ApiError(ApiErrorKind.NoAnswer, "workflow"));
        Assert.Equal("workflow", (await ReadAsync()).Error!.Message);

        _projects.GetAsync("SHOP", _ct).Returns(new ApiError(ApiErrorKind.NotFound, "project"));
        Assert.Equal("project", (await ReadAsync()).Error!.Message);
    }

    private Task<ApiResult<ProjectContent>> ReadAsync() => new ProjectReader(_projects, _items, _links).ReadAsync("SHOP", _ct);

    private static Item ItemOf(string number, string type) =>
        new(SmallProject.IdOf(number), number, type, "~", 1, true, 1, "draft", new Dictionary<string, System.Text.Json.JsonElement>(), DateTime.UnixEpoch);

    private static Link LinkOf(string from, string to) =>
        new(Guid.NewGuid(), "verifies", new LinkEnd(SmallProject.IdOf(from), 1), new LinkEnd(SmallProject.IdOf(to), 1), Suspect: false, ReviewedVersion: 1);
}
