using System.Net;
using Wreq.Web.Api;

namespace Wreq.Web.Tests.Api;

public class WreqApiTests
{
    private readonly StubApi _handler = new();

    private WreqApi Api => new(new HttpClient(_handler) { BaseAddress = new Uri("http://api.test/") }, SignedIn.Session());

    [Fact]
    public async Task Items_are_read_with_text_and_number_fields()
    {
        _handler.Body = """
            [{"id":"8023f4df-db9f-47fa-9a0f-4ac941514dc9","type":"requirement","path":"~/a","version":2,"revision":5,"status":"approved",
              "fields":{"title":"Search","estimate":3},"createdAtUtc":"2026-12-29T15:24:42.082Z","createdBy":{"id":"00000000-0000-4000-8000-0000000000aa","name":"Ana"},
              "updatedAtUtc":"2026-12-29T15:24:42.082Z","updatedBy":{"id":"00000000-0000-4000-8000-0000000000aa","name":"Ana"}}]
            """;

        var item = Assert.Single(await Api.GetItemsAsync("WREQ"));

        Assert.Equal("Search", item.Title);
        Assert.Equal("3", item.Text("estimate"));
        Assert.Null(item.Text("text"));
        Assert.Equal(["http://api.test/projects/WREQ/items"], _handler.Requests);
    }

    [Fact]
    public async Task Each_method_calls_its_endpoint_once_with_the_key_escaped()
    {
        _handler.Body = "[]";
        await Api.GetProjectsAsync();
        await Api.GetLinksAsync("A/B");
        _handler.Body = """{"name":"default","version":1,"definition":{"itemTypes":[],"linkTypes":[]}}""";
        await Api.GetWorkflowAsync("A/B");

        Assert.Equal(
            ["http://api.test/projects", "http://api.test/projects/A%2FB/links", "http://api.test/projects/A%2FB/workflow"],
            _handler.Requests);
    }

    [Fact]
    public async Task Versions_are_read_as_a_list_and_one_by_one()
    {
        var id = Guid.Parse("8023f4df-db9f-47fa-9a0f-4ac941514dc9");
        _handler.Body = """[{"version":1,"status":"approved","createdAtUtc":"2026-12-29T15:24:42Z","createdBy":{"id":"00000000-0000-4000-8000-0000000000aa","name":"Ana"}},{"version":2,"status":"draft","createdAtUtc":"2026-12-30T15:24:42Z","createdBy":{"id":"00000000-0000-4000-8000-0000000000aa","name":"Ana"}}]""";
        Assert.Equal([(1, "approved", "Ana"), (2, "draft", "Ana")], (await Api.GetVersionsAsync("A/B", id)).Select(v => (v.Version, v.Status, v.CreatedBy.Name)));

        _handler.Body = """{"version":1,"status":"approved","fields":{"title":"Search"},"createdAtUtc":"2026-12-29T15:24:42Z","createdBy":{"id":"00000000-0000-4000-8000-0000000000aa","name":"Ana"}}""";
        Assert.Equal("Search", (await Api.GetVersionAsync("A/B", id, 1)).Fields["title"].GetString());

        Assert.Equal([$"http://api.test/projects/A%2FB/items/{id}/versions", $"http://api.test/projects/A%2FB/items/{id}/versions/1"], _handler.Requests);
    }

    [Fact]
    public async Task A_problem_response_becomes_its_detail()
    {
        _handler.Status = HttpStatusCode.NotFound;
        _handler.Body = """{"title":"Not found","status":404,"detail":"There is no project NOPE."}""";

        var error = await Assert.ThrowsAsync<WreqApiException>(() => Api.GetItemsAsync("NOPE"));

        Assert.Equal("There is no project NOPE.", error.Message);
        Assert.Equal(HttpStatusCode.NotFound, error.Status);
    }

    [Fact]
    public async Task Other_failures_get_a_readable_message()
    {
        _handler.Status = HttpStatusCode.BadGateway;
        _handler.Body = "<html>";
        Assert.Contains("502", (await Assert.ThrowsAsync<WreqApiException>(() => Api.GetProjectsAsync())).Message, StringComparison.Ordinal);

        _handler.Status = HttpStatusCode.OK;
        Assert.Contains("does not understand", (await Assert.ThrowsAsync<WreqApiException>(() => Api.GetProjectsAsync())).Message, StringComparison.Ordinal);

        _handler.Failure = new HttpRequestException("refused");
        var error = await Assert.ThrowsAsync<WreqApiException>(() => Api.GetProjectsAsync());
        Assert.Equal("Cannot reach the wreq API at http://api.test/. Is it running?", error.Message);
        Assert.Null(error.Status);
    }

    [Fact]
    public async Task Changes_are_sent_with_the_method_address_and_body_the_api_expects()
    {
        var (id, other) = (Guid.Parse("8023f4df-db9f-47fa-9a0f-4ac941514dc9"), Guid.Parse("75014b30-1db0-4fc0-afee-60a252feb7f0"));
        _handler.Body = $$$"""{"id":"{{{id}}}","type":"requirement","path":"~/a","version":1,"revision":2,"status":"draft","fields":{},"updatedAtUtc":"2026-12-29T15:24:42Z"}""";
        var fields = new Dictionary<string, object> { ["title"] = "Search", ["estimate"] = 3L };

        Assert.Equal(2, (await Api.GetItemAsync("A/B", id)).Revision);
        await Api.CreateItemAsync("A/B", new NewItem("requirement", "~/a", fields, new Dictionary<string, IReadOnlyList<Guid>> { ["derivesFrom"] = [other] }));
        await Api.UpdateItemAsync("A/B", id, new ItemChange(2, "~/b", fields));
        await Api.SetStatusAsync("A/B", id, new StatusChange(2, "approved"));
        _handler.Body = $$$"""{"id":"{{{id}}}","type":"verifies","from":{"id":"{{{id}}}","type":"a","version":1},"to":{"id":"{{{other}}}","type":"b","version":1},"suspect":false,"reviewedVersion":1}""";
        await Api.CreateLinkAsync("A/B", new NewLink("verifies", id, other));
        await Api.ReviewLinkAsync("A/B", id, new LinkReview(2));
        _handler.Status = HttpStatusCode.NoContent;
        _handler.Body = "";
        await Api.RemoveLinkAsync("A/B", id);

        Assert.Equal(
            [
                $"GET /projects/A%2FB/items/{id} ",
                $$$"""POST /projects/A%2FB/items {"type":"requirement","path":"~/a","fields":{"title":"Search","estimate":3},"links":{"derivesFrom":["{{{other}}}"]}}""",
                $$$"""PUT /projects/A%2FB/items/{{{id}}} {"revision":2,"path":"~/b","fields":{"title":"Search","estimate":3}}""",
                $$$"""PUT /projects/A%2FB/items/{{{id}}}/status {"revision":2,"status":"approved"}""",
                $$$"""POST /projects/A%2FB/links {"type":"verifies","from":"{{{id}}}","to":"{{{other}}}"}""",
                $$$"""PUT /projects/A%2FB/links/{{{id}}}/review {"version":2}""",
                $"DELETE /projects/A%2FB/links/{id} ",
            ],
            _handler.Sent);
    }

    [Fact]
    public async Task Projects_are_created_and_deleted_and_workflows_listed()
    {
        _handler.Body = """{"key":"SHOP","name":"Shop","workflow":{"name":"default","version":2},"createdAtUtc":"2026-12-30T15:24:42Z"}""";
        Assert.Equal("SHOP", (await Api.CreateProjectAsync(new NewProject("SHOP", "Shop", new WorkflowReference("default", 2)))).Key);
        _handler.Body = """[{"name":"default","version":1,"hash":"a","createdAtUtc":"2026-12-30T15:24:42Z"},{"name":"default","version":2,"hash":"b","createdAtUtc":"2026-12-30T15:24:42Z"}]""";
        Assert.Equal([new WorkflowReference("default", 1), new WorkflowReference("default", 2)], await Api.GetWorkflowsAsync());
        _handler.Status = HttpStatusCode.NoContent;
        _handler.Body = "";
        await Api.DeleteProjectAsync("A/B");

        Assert.Equal(
            [
                """POST /projects {"key":"SHOP","name":"Shop","workflow":{"name":"default","version":2}}""",
                "GET /workflows ",
                "DELETE /projects/A%2FB ",
            ],
            _handler.Sent);
    }

    [Fact]
    public async Task Refused_values_are_reported_by_place()
    {
        _handler.Status = HttpStatusCode.BadRequest;
        _handler.Body = """{"title":"The item is not valid.","status":400,"errors":{"fields.title":["Required."],"path":["Required.","Too long."]},"code":"item.invalid"}""";

        var error = await Assert.ThrowsAsync<WreqApiException>(() => Api.CreateItemAsync("WREQ", new NewItem("requirement", "", new Dictionary<string, object>(), new Dictionary<string, IReadOnlyList<Guid>>())));

        Assert.Equal(("The item is not valid.", "item.invalid"), (error.Message, error.Code));
        Assert.Equal(["Required."], error.Errors["fields.title"]);
        Assert.Equal(["Required.", "Too long."], error.Errors["path"]);
    }

    [Fact]
    public async Task Signing_in_and_out_and_the_account_have_their_own_requests()
    {
        var id = Guid.Parse("8023f4df-db9f-47fa-9a0f-4ac941514dc9");
        _handler.Body = $$$"""{"token":"new","expiresAtUtc":"2027-01-13T15:24:42Z","user":{"id":"{{{id}}}","name":"Ana"}}""";
        Assert.Equal(new SignIn("new", new User(id, "Ana")), await Api.SignInAsync("ana@example.com", "secret"));
        await Api.SignOutAsync("this one");
        await Api.ChangePasswordAsync(new PasswordChange("old", "new"));
        _handler.Body = $$$"""[{"id":"{{{id}}}","name":"laptop","createdAtUtc":"2026-12-30T10:00:00Z","lastUsedAtUtc":null,"expiresAtUtc":"2027-03-30T10:00:00Z"}]""";
        Assert.Null(Assert.Single(await Api.GetTokensAsync()).LastUsedAtUtc);
        _handler.Body = $$$"""{"id":"{{{id}}}","name":"laptop","createdAtUtc":"2026-12-30T10:00:00Z","expiresAtUtc":"2027-03-30T10:00:00Z","token":"shown once"}""";
        Assert.Equal(new NewAgentToken("laptop", "shown once"), await Api.CreateTokenAsync(new NewToken("laptop", 90)));
        await Api.WithdrawTokenAsync(id);

        Assert.Equal(
            [
                """POST /sign-in {"email":"ana@example.com","password":"secret"}""",
                "POST /sign-out ",
                """PUT /account/password {"currentPassword":"old","newPassword":"new"}""",
                "GET /account/tokens ",
                """POST /account/tokens {"name":"laptop","days":90}""",
                $"DELETE /account/tokens/{id} ",
            ],
            _handler.Sent);
        Assert.Equal([null, "this one", "old-token", "old-token", "old-token", "old-token"], _handler.Tokens);
    }
}
