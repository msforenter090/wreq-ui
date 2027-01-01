using System.Net;
using Microsoft.AspNetCore.Components;
using Wreq.Web.Api;
using Wreq.Web.Auth;

namespace Wreq.Web.Tests.Api;

public sealed class ApiConnectionTests
{
    private const string Ended = """{ "detail": "This needs a valid token.", "code": "auth.required" }""";
    private const string Shop = """{ "key": "SHOP", "name": "Web shop", "workflow": { "name": "wreq", "version": 2 } }""";
    private const string Create = """POST http://wreq.test/base/v1/projects Bearer {0} {"key":"SHOP","name":"Web shop","workflow":{"name":"wreq","version":2}}""";

    private readonly FakeApi _api = new();
    private readonly FakeCookie _cookie = new("old-token");
    private readonly UserSession _session;
    private readonly ProjectApi _projects;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public ApiConnectionTests()
    {
        _session = new UserSession(_cookie);
        _projects = new ProjectApi(new ApiConnection(_api.Client(), _session));
    }

    // AC-65
    [Fact]
    public async Task What_was_refused_is_sent_again_after_signing_in()
    {
        _api.Refuse(HttpStatusCode.Unauthorized, Ended).Answer(HttpStatusCode.Created, Shop);
        var creating = CreateAsync();
        await WaitForQuestionAsync();
        Assert.False(creating.IsCompleted);

        _session.SignedInAgain("new-token");

        Assert.Equal("SHOP", (await creating).Value.Key);
        Assert.Equal([Create.Replace("{0}", "old-token"), Create.Replace("{0}", "new-token")], _api.Requests);
        Assert.False(_session.IsAsking);
    }

    [Fact]
    public async Task Without_signing_in_nothing_is_sent_and_the_next_try_asks_again()
    {
        _api.Refuse(HttpStatusCode.Unauthorized, Ended).Refuse(HttpStatusCode.Unauthorized, Ended).Answer(HttpStatusCode.OK, Shop);
        var first = CreateAsync();
        await WaitForQuestionAsync();
        _session.NotNow();

        Assert.Equal(ApiErrorKind.NotSignedIn, (await first).Error!.Kind);
        Assert.True(_session.HasEnded);
        Assert.Single(_api.Requests);

        var second = CreateAsync();
        await WaitForQuestionAsync();
        _session.SignedInAgain("new-token");

        Assert.True((await second).IsSuccess);
        Assert.False(_session.HasEnded);
    }

    [Fact]
    public async Task Several_requests_ask_only_once()
    {
        var late = new TaskCompletionSource();
        _api.Refuse(HttpStatusCode.Unauthorized, Ended)
            .Refuse(HttpStatusCode.Unauthorized, Ended)
            .Fail(async _ =>
            {
                await late.Task;
                return new HttpResponseMessage(HttpStatusCode.Unauthorized) { Content = new StringContent(Ended, new System.Net.Http.Headers.MediaTypeHeaderValue("application/problem+json")) };
            })
            .Answer(HttpStatusCode.OK, Shop)
            .Answer(HttpStatusCode.OK, Shop)
            .Answer(HttpStatusCode.OK, Shop);
        var questions = 0;
        _session.Changed += () => questions += _session.IsAsking ? 1 : 0;

        // On a page, everything runs one after the other.
        await Dispatcher.CreateDefault().InvokeAsync(async () =>
        {
            var requests = new[] { CreateAsync(), CreateAsync(), CreateAsync() };
            await WaitForQuestionAsync();
            _session.SignedInAgain("new-token");

            // This refusal is about the old token too, but there is a new one by now.
            late.SetResult();

            Assert.All(await Task.WhenAll(requests), result => Assert.True(result.IsSuccess));
        });
        Assert.Equal(1, questions);
    }

    [Fact]
    public async Task A_page_stays_with_its_user_when_the_cookie_changes()
    {
        _api.Answer(HttpStatusCode.OK, Shop).Answer(HttpStatusCode.OK, Shop);
        await CreateAsync();
        _cookie.Token = "token of somebody else";
        await CreateAsync();

        Assert.All(_api.Requests, request => Assert.Contains("old-token", request));
    }

    // AC-38
    [Fact]
    public async Task Everything_goes_to_the_API()
    {
        var account = new AccountApi(new ApiConnection(_api.Client(), _session));
        var signIn = new SignInApi(_api.Client());
        var id = Guid.Parse("0199a1b2-0000-7000-8000-000000000001");
        var other = Guid.Parse("0199a1b2-0000-7000-8000-000000000002");
        var items = new ItemApi(new ApiConnection(_api.Client(), _session));
        var links = new LinkApi(new ApiConnection(_api.Client(), _session));
        var history = new HistoryApi(new ApiConnection(_api.Client(), _session));
        _api.Answer(HttpStatusCode.OK, """{ "items": [{ "key": "SHOP", "name": "Web shop", "workflow": { "name": "wreq", "version": 2 } }] }""")
            .Answer(HttpStatusCode.OK, Shop)
            .Answer(HttpStatusCode.NoContent)
            .Answer(HttpStatusCode.OK, """{ "items": [{ "name": "wreq", "version": 1, "createdAtUtc": "2027-01-01T00:00:00Z" }] }""")
            .Answer(HttpStatusCode.OK, """
                {
                  "name": "wreq", "version": 1,
                  "itemTypes": [{ "name": "requirement", "kind": "item", "prefix": "REQ", "fields": [{ "name": "text", "type": "markdown", "required": true, "values": [], "min": null, "max": null }, { "name": "size", "type": "integer", "required": false, "values": [], "min": 0, "max": 9 }, { "name": "kind", "type": "enum", "required": false, "values": ["a", "b"], "min": null, "max": null }], "statuses": ["draft"], "initialStatus": "draft", "obsoleteStatuses": ["dropped"] }],
                  "linkTypes": [{ "name": "verifies", "from": "criterion", "to": "requirement", "suspectOnChange": true, "required": true }]
                }
                """)
            .Answer(HttpStatusCode.OK, $$"""{ "items": [{ "id": "{{id}}", "number": "REQ-1", "type": "requirement", "path": "~/a", "version": 2, "versionOpen": false, "revision": 5, "status": "draft", "fields": { "title": "Pay", "estimate": 3 }, "updatedAtUtc": "2027-01-01T08:30:00Z" }] }""")
            .Answer(HttpStatusCode.OK, $$"""{ "items": [{ "id": "{{id}}", "type": "verifies", "from": { "id": "{{other}}", "number": "AC-1", "version": 1 }, "to": { "id": "{{id}}", "number": "REQ-1", "version": 2 }, "suspect": true, "reviewedVersion": 1 }] }""")
            .Answer(HttpStatusCode.OK, $$"""{ "id": "{{id}}" }""")
            .Answer(HttpStatusCode.Created, $$"""{ "id": "{{other}}", "number": "AC-1", "type": "criterion", "path": "~/a", "version": 1, "versionOpen": true, "revision": 1, "status": "draft", "fields": { "title": "Paid" }, "updatedAtUtc": "2027-01-01T08:30:00Z" }""")
            .Answer(HttpStatusCode.OK, $$"""{ "id": "{{id}}" }""")
            .Answer(HttpStatusCode.NoContent)
            .Answer(HttpStatusCode.Created, $$"""{ "id": "{{id}}", "type": "verifies", "from": { "id": "{{other}}", "version": 1 }, "to": { "id": "{{id}}", "version": 2 }, "suspect": false, "reviewedVersion": 2 }""")
            .Answer(HttpStatusCode.NoContent)
            .Answer(HttpStatusCode.OK, $$"""{ "id": "{{id}}", "type": "verifies", "suspect": false, "reviewedVersion": 3 }""")
            .Answer(HttpStatusCode.OK, $$"""{ "items": [{ "version": 1, "status": "approved", "open": false, "createdAtUtc": "2027-01-01T08:30:00Z", "createdBy": { "id": "{{other}}", "name": "Ana" } }] }""")
            .Answer(HttpStatusCode.OK, $$"""{ "version": 1, "status": "approved", "open": false, "createdAtUtc": "2027-01-01T08:30:00Z", "createdBy": { "id": "{{other}}", "name": "Ana" }, "fields": { "title": "Pay", "estimate": 3 } }""")
            .Answer(HttpStatusCode.OK, $$"""{ "items": [{ "version": 1, "from": "draft", "to": "approved", "changedAtUtc": "2027-01-01T09:30:00Z", "changedBy": { "id": "{{other}}", "name": "Ben" } }] }""")
            .Answer(HttpStatusCode.OK, $$"""{ "id": "{{id}}", "name": "Ana", "email": "ana@example.org" }""")
            .Answer(HttpStatusCode.NoContent)
            .Answer(HttpStatusCode.OK, $$"""{ "items": [{ "id": "{{id}}", "name": "Laptop", "createdAtUtc": "2027-01-01T00:00:00Z", "lastUsedAtUtc": null, "expiresAtUtc": "2027-04-01T00:00:00Z" }] }""")
            .Answer(HttpStatusCode.Created, """{ "id": "x", "name": "Laptop", "createdAtUtc": "2027-01-01T00:00:00Z", "expiresAtUtc": "2027-04-01T00:00:00Z", "token": "wreq_1" }""")
            .Answer(HttpStatusCode.NoContent)
            .Answer(HttpStatusCode.OK, $$"""{ "token": "t", "expiresAtUtc": "2027-01-15T00:00:00Z", "user": { "id": "{{id}}", "name": "Ana" } }""")
            .Answer(HttpStatusCode.NoContent);

        Assert.Equal("Web shop", Assert.Single((await _projects.ListAsync(Ct)).Value).Name);
        Assert.True((await _projects.GetAsync("a/../b?c", Ct)).IsSuccess);
        Assert.True((await _projects.DeleteAsync("SHOP", Ct)).IsSuccess);
        Assert.Equal([new WorkflowRef("wreq", 1)], (await _projects.ListWorkflowsAsync(Ct)).Value);

        var workflow = (await _projects.GetWorkflowAsync("a b", Ct)).Value;
        var type = Assert.Single(workflow.ItemTypes);
        Assert.Equal(("requirement", "item", "REQ", "draft", "draft"), (type.Name, type.Kind, type.Prefix, Assert.Single(type.Statuses), type.InitialStatus));
        Assert.Equal(["dropped"], type.ObsoleteStatuses);
        Assert.Equal(["text", "size", "kind"], type.Fields.Select(field => field.Name));
        Assert.Equal((true, 0L, 9L), (type.Fields[0].Required, type.Fields[1].Min, type.Fields[1].Max));
        Assert.Equal(["a", "b"], type.Fields[2].Values);
        Assert.Equal(new LinkType("verifies", "criterion", "requirement", SuspectOnChange: true, Required: true), Assert.Single(workflow.LinkTypes));
        var item = Assert.Single((await items.ListAsync("a b", Ct)).Value);
        Assert.Equal((id, "REQ-1", "requirement", "~/a", "draft", "Pay"), (item.Id, item.Number, item.Type, item.Path, item.Status, item.Title));
        Assert.Equal((2, false, 5, "3", null, new DateTime(2027, 1, 1, 8, 30, 0)), (item.Version, item.VersionOpen, item.Revision, item.TextOf("estimate"), item.TextOf("text"), item.UpdatedAtUtc));
        Assert.Equal(
            new Link(id, "verifies", new LinkEnd(other, 1), new LinkEnd(id, 2), Suspect: true, ReviewedVersion: 1),
            Assert.Single((await links.ListAsync("a b", Ct)).Value));
        Assert.True((await items.ChangeStatusAsync("a b", id, 5, "approved", Ct)).IsSuccess);
        var created = await items.CreateAsync(
            "a b", "criterion", "~/a", new Dictionary<string, object> { ["title"] = "Paid \u00fc" }, new Dictionary<string, IReadOnlyList<Guid>> { ["verifies"] = [id] }, Ct);
        Assert.Equal(other, created.Value.Id);
        Assert.True((await items.UpdateAsync("a b", id, 5, "~/b", new Dictionary<string, object> { ["title"] = "Pay", ["estimate"] = 4L, ["kind"] = "x" }, Ct)).IsSuccess);
        Assert.True((await items.RemoveAsync("a b", id, 6, Ct)).IsSuccess);
        Assert.True((await links.CreateAsync("a b", "verifies", other, id, Ct)).IsSuccess);
        Assert.True((await links.RemoveAsync("a b", id, Ct)).IsSuccess);
        Assert.True((await links.ReviewAsync("a b", id, 3, Ct)).IsSuccess);
        Assert.Equal(new ItemVersion(1, "approved", new(2027, 1, 1, 8, 30, 0), new("Ana")), Assert.Single((await history.ListVersionsAsync("a b", id, Ct)).Value));
        var version = (await history.GetVersionAsync("a b", id, 1, Ct)).Value;
        Assert.Equal((1, "Pay", "3", null), (version.Version, version.Fields.TextOf("title"), version.Fields.TextOf("estimate"), version.Fields.TextOf("text")));
        Assert.Equal(new StatusChange(1, "draft", "approved", new(2027, 1, 1, 9, 30, 0), new("Ben")), Assert.Single((await history.ListStatusChangesAsync("a b", id, Ct)).Value));

        Assert.Equal(new Account(id, "Ana", "ana@example.org"), (await account.GetAsync(Ct)).Value);
        Assert.True((await account.ChangePasswordAsync("a", "b", Ct)).IsSuccess);
        Assert.Null(Assert.Single((await account.ListTokensAsync(Ct)).Value).LastUsedAtUtc);
        Assert.Equal("wreq_1", (await account.CreateTokenAsync("Laptop", 30, Ct)).Value.Token);
        Assert.True((await account.WithdrawTokenAsync(id, Ct)).IsSuccess);
        Assert.Equal(new SignedIn("t", new SignedInUser(id, "Ana")), (await signIn.SignInAsync("ana@example.org", "p", Ct)).Value);
        Assert.True((await signIn.SignOutAsync("t", Ct)).IsSuccess);

        Assert.Equal(
            [
                "GET v1/projects Bearer old-token",
                "GET v1/projects/a%2F..%2Fb%3Fc Bearer old-token",
                "DELETE v1/projects/SHOP Bearer old-token",
                "GET v1/workflows Bearer old-token",
                "GET v1/projects/a%20b/workflow Bearer old-token",
                "GET v1/projects/a%20b/items Bearer old-token",
                "GET v1/projects/a%20b/links Bearer old-token",
                $$"""PUT v1/projects/a%20b/items/{{id}}/status Bearer old-token {"revision":5,"status":"approved"}""",
                $$$"""POST v1/projects/a%20b/items Bearer old-token {"type":"criterion","path":"~/a","fields":{"title":"Paid \u00FC"},"links":{"verifies":["{{{id}}}"]}}""",
                $$$"""PUT v1/projects/a%20b/items/{{{id}}} Bearer old-token {"revision":5,"path":"~/b","fields":{"title":"Pay","estimate":4,"kind":"x"}}""",
                $"DELETE v1/projects/a%20b/items/{id}?revision=6 Bearer old-token",
                $$"""POST v1/projects/a%20b/links Bearer old-token {"type":"verifies","from":"{{other}}","to":"{{id}}"}""",
                $"DELETE v1/projects/a%20b/links/{id} Bearer old-token",
                $$"""PUT v1/projects/a%20b/links/{{id}}/review Bearer old-token {"version":3}""",
                $"GET v1/projects/a%20b/items/{id}/versions Bearer old-token",
                $"GET v1/projects/a%20b/items/{id}/versions/1 Bearer old-token",
                $"GET v1/projects/a%20b/items/{id}/status-changes Bearer old-token",
                "GET v1/account Bearer old-token",
                """PUT v1/account/password Bearer old-token {"currentPassword":"a","newPassword":"b"}""",
                "GET v1/account/tokens Bearer old-token",
                """POST v1/account/tokens Bearer old-token {"name":"Laptop","days":30}""",
                $"DELETE v1/account/tokens/{id} Bearer old-token",
                """POST v1/sign-in - {"email":"ana@example.org","password":"p"}""",
                "POST v1/sign-out Bearer t",
            ],
            _api.Requests.Select(request => request.Replace(FakeApi.Address.AbsoluteUri, "")));
    }

    private Task<ApiResult<Project>> CreateAsync() => _projects.CreateAsync("SHOP", "Web shop", new WorkflowRef("wreq", 2), Ct);

    private async Task WaitForQuestionAsync()
    {
        for (var i = 0; !_session.IsAsking; i++)
        {
            Assert.True(i < 1000, "Nobody was asked to sign in again.");
            await Task.Delay(5, Ct);
        }
    }
}
