using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Routing;
using NSubstitute;
using Wreq.Web.Api;

namespace Wreq.Web.Tests.Pages;

public sealed class ItemFormTests : PageTest
{
    private static readonly Guid _req1 = SmallProject.IdOf("REQ-1");
    private static readonly Guid _req2 = SmallProject.IdOf("REQ-2");

    private static readonly ApiError _changedElsewhere = new(ApiErrorKind.Refused, "The item was changed.", "item.staleRevision");

    private readonly SmallProject _project = new SmallProject()
        .With("~/b", "REQ-1").With("~/a", "REQ-2", "AC-1").With("~/a/c", "ADR-1").Link("verifies", "AC-1", "REQ-1")
        .Set("REQ-1", "text", "Old text").Set("REQ-1", "kind", "usability").Change("REQ-1", item => item with { Revision = 7 });

    private IReadOnlyDictionary<string, object>? _sent;
    private IReadOnlyDictionary<string, IReadOnlyList<Guid>>? _sentLinks;

    // AC-25
    [Fact]
    public void The_form_follows_from_the_workflow()
    {
        var page = Open("");

        Click(page, "New item");

        Assert.Equal("New requirement", page.Find(".item-form h2").TextContent);
        Assert.Equal(["Type", "Path", "Title", "Kind", "Priority", "Estimate", "Text", "Rationale"], Texts(page, ".item-form label"));
        Assert.Equal(["Type", "Path", "Title", "Kind"], Texts(page, ".item-form .required"));
        Assert.Equal(["INPUT", "SELECT", "INPUT", "TEXTAREA"], new[] { "Title", "Kind", "Estimate", "Text" }.Select(label => Field(page, label).NodeName));
        Assert.Equal(["Choose one", "functional", "usability"], Options(page, "Kind"));
        Assert.Equal(["None", "must", "should"], Options(page, "Priority"));
        Assert.Equal(["Requirement", "Acceptance criterion", "Screen", "Behavioral test", "Decision"], Options(page, "Type"));
        Assert.Equal("0 or more", NoteAt(page, "Estimate").Trim());
        Assert.Equal(["~/a", "~/a/c", "~/b"], page.FindAll($"#{Field(page, "Path").GetAttribute("list")} option").Select(option => option.GetAttribute("value")));
        Assert.True(page.FindAll("button").Single(button => button.TextContent == "New item").HasAttribute("disabled"));
    }

    // AC-39: this workflow has nothing in common with that of wreq.
    [Fact]
    public async Task The_form_works_for_any_workflow()
    {
        var workflow = SmallProject.WorkflowOf(
            [
                SmallProject.Type("risk", "RSK", new("severity", "enum", Required: true, ["low", "high"], null, null), new("costInEUR", "integer", Required: false, [], 1, 9)),
                SmallProject.Type("safetyMeasure", "MSR", SmallProject.Markdown("howItHelps")),
            ],
            [new("reduces", "safetyMeasure", "risk", SuspectOnChange: true, Required: true)]);
        Creating(Invalid(new() { ["fields.howItHelps"] = ["Say more."] }));
        var page = OpenProject(new SmallProject(workflow).With("~/fire", "RSK-1").Set("RSK-1", "severity", "high"), $"/projects/SHOP?item={SmallProject.IdOf("RSK-1")}");

        Click(page, "Edit");
        Assert.Equal(["Path", "Title", "Severity", "Cost in EUR"], Texts(page, ".item-form label"));
        Assert.Equal(["low", "high"], Options(page, "Severity"));
        Assert.Equal("1 to 9", NoteAt(page, "Cost in EUR").Trim());

        Click(page, "Cancel");
        Click(page, "Add safety measure");
        Assert.Equal(["Type", "Path", "Title", "How it helps"], Texts(page, ".item-form label"));
        Type(page, "Title", "Alarm");
        await SaveAsync(page);

        await Items.Received(1).CreateAsync("SHOP", "safetyMeasure", "~/fire", Arg.Any<IReadOnlyDictionary<string, object>>(), _sentLinks!, Arg.Any<CancellationToken>());
        Assert.Equal([SmallProject.IdOf("RSK-1")], Assert.Single(_sentLinks!, links => links.Key == "reduces").Value);
        Assert.Contains("Say more.", NoteAt(page, "How it helps"));
    }

    // AC-26
    [Theory]
    [InlineData("?path=~/a&type=acceptanceCriterion", "~/a", "acceptanceCriterion")]
    [InlineData("?path=~/a", "~/a", "requirement")]
    [InlineData("?type=nothing", "~", "requirement")]
    public void A_new_item_starts_with_the_filters(string filters, string path, string type)
    {
        var page = Open("/items" + filters);

        Click(page, "New item");

        Assert.Equal((path, type), (Field(page, "Path").GetAttribute("value"), Field(page, "Type").GetAttribute("value")));
    }

    // AC-34
    [Fact]
    public async Task A_criterion_is_stored_together_with_its_link_and_selected()
    {
        Items.CreateAsync("SHOP", "acceptanceCriterion", "~/b", default!, default!, default).ReturnsForAnyArgs(call =>
        {
            _sent = call.ArgAt<IReadOnlyDictionary<string, object>>(3);
            _sentLinks = call.ArgAt<IReadOnlyDictionary<string, IReadOnlyList<Guid>>>(4);
            _project.With("~/b", "AC-2").Link("verifies", "AC-2", "REQ-1");
            return (ApiResult<Item>)_project.Read()[SmallProject.IdOf("AC-2")];
        });
        var page = Open($"?item={_req1}");
        Assert.Equal(["Add acceptance criterion", "Add screen", "Add derived requirement", "Link an existing item"], Texts(page, ".add button"));

        Click(page, "Add acceptance criterion");
        Assert.Equal("New acceptance criterion", page.Find(".item-form h2").TextContent);
        Assert.Equal(["REQ-1 Title of REQ-1"], Texts(page, ".links li"));
        Type(page, "Title", "Paid twice");
        await SaveAsync(page);

        await Items.Received(1).CreateAsync("SHOP", "acceptanceCriterion", "~/b", _sent!, _sentLinks!, Arg.Any<CancellationToken>());
        Assert.Equal([new("title", "Paid twice")], _sent!);
        Assert.Equal([_req1], Assert.Single(_sentLinks!, links => links.Key == "verifies").Value);
        Assert.Equal($"/projects/SHOP?item={SmallProject.IdOf("AC-2")}", Address);
        Assert.Equal("Title of AC-2", page.Find(".details h2").TextContent);
        Assert.Empty(page.FindAll(".item-form, dialog"));
    }

    // REQ-24
    [Fact]
    public async Task More_links_can_be_chosen_before_the_item_is_saved()
    {
        Creating(Invalid(new() { ["links.verifies[1]"] = ["Not this one."], ["links.verifies"] = ["Too many."] }));
        var page = Open($"?item={_req1}");
        Click(page, "Add acceptance criterion");

        Click(page, "Add a link");
        page.Find(".picker input").Input("title");
        Assert.Equal(["REQ-2 Title of REQ-2"], Texts(page, ".picker li"));
        Click(page, "REQ-2 Title of REQ-2");
        Assert.Equal(["REQ-1 Title of REQ-1", "REQ-2 Title of REQ-2"], Texts(page, ".links li"));
        Assert.Empty(page.FindAll(".picker"));

        await SaveAsync(page);
        Assert.Equal([_req1, _req2], _sentLinks!["verifies"]);
        Assert.Equal(["REQ-1 Title of REQ-1", "REQ-2 Title of REQ-2 Not this one."], Texts(page, ".links li"));
        Assert.Contains("Too many.", Text(page.Find(".links")));
        Assert.DoesNotContain("Too many.", page.Find("[role=alert]").TextContent);

        Click(page, "Remove the link to REQ-1");
        Assert.Equal(["REQ-2 Title of REQ-2"], page.FindAll(".links li").Select(link => Text(link).Replace(" Not this one.", "")));
    }

    // REQ-18
    [Fact]
    public void Another_type_keeps_what_both_types_have()
    {
        var page = Open("");
        Click(page, "New item");
        Type(page, "Title", "Pay");
        Type(page, "Text", "How");

        Field(page, "Type").Change("decision");
        Assert.Equal(["Type", "Path", "Title", "Context"], Texts(page, ".item-form label"));
        Assert.Equal("Pay", Field(page, "Title").GetAttribute("value"));

        Field(page, "Type").Change("requirement");
        Assert.Equal("How", Field(page, "Text").GetAttribute("value"));
    }

    // AC-27
    [Fact]
    public void The_preview_takes_the_place_of_the_text()
    {
        var page = Edit();
        Type(page, "Text", "**important**");
        Assert.Empty(page.FindAll(".preview"));

        Click(page, "Preview of Text");
        Assert.Equal("important", page.Find(".preview strong").TextContent);
        Assert.True(Field(page, "Text").HasAttribute("hidden"));

        Click(page, "Preview of Text");
        Assert.Empty(page.FindAll(".preview"));
        Assert.Equal(("**important**", false), (Field(page, "Text").GetAttribute("value"), Field(page, "Text").HasAttribute("hidden")));
    }

    // REQ-16
    [Fact]
    public void The_preview_shows_HTML_as_text()
    {
        var page = Edit();
        Type(page, "Text", "<img src=x> [a](javascript:alert(1))");

        Click(page, "Preview of Text");

        Assert.Empty(page.FindAll(".preview :is(img, a[href])"));
        Assert.Equal("<img src=x> a", Text(page.Find(".preview")));
    }

    // AC-54
    [Fact]
    public void In_the_wide_form_the_preview_follows_the_typing()
    {
        var page = Open($"/read?item={SmallProject.IdOf("ADR-1")}");
        Click(page, "Edit");
        Assert.Contains("wide", page.Find(".item-form").ClassList);
        Assert.Equal(["Nothing typed yet."], Texts(page, ".preview"));

        Type(page, "Context", "## Costs");

        Assert.Equal("Costs", page.Find(".preview :is(h3, h4)").TextContent);
    }

    // REQ-41
    [Fact]
    public void A_document_opens_in_full_width()
    {
        var usual = SmallProject.Usual;
        var project = new SmallProject(usual with { ItemTypes = [.. usual.ItemTypes.Select(type => type.Name == "decision" ? type with { Kind = "document" } : type)] })
            .With("~", "ADR-1", "REQ-1");
        var page = OpenProject(project, $"/projects/SHOP?item={SmallProject.IdOf("ADR-1")}");

        Click(page, "Edit");
        Assert.Contains("wide", page.Find(".item-form").ClassList);
        Click(page, "Cancel");

        Click(page, "New item");
        Assert.DoesNotContain("wide", page.Find(".item-form").ClassList);
        Field(page, "Type").Change("decision");
        Assert.Contains("wide", page.Find(".item-form").ClassList);
    }

    // AC-55
    [Fact]
    public void The_form_can_be_made_wide_and_narrow_again()
    {
        var page = Edit();
        Type(page, "Title", "Mine");

        Click(page, "Full width");
        Assert.Empty(page.FindAll(".map"));
        Assert.Equal("Mine", Field(page, "Title").GetAttribute("value"));

        Click(page, "Show the view beside it");
        Assert.Single(page.FindAll(".map"));
        Assert.Equal("Mine", Field(page, "Title").GetAttribute("value"));
    }

    // AC-28
    [Fact]
    public async Task What_is_wrong_is_said_at_its_field_and_nothing_typed_is_lost()
    {
        Updating(Invalid(new() { ["fields.estimate"] = ["Has to be a whole number."], ["path"] = ["A path starts with ~/."], ["fields.other"] = ["Something else."] }));
        var page = Edit();
        Type(page, "Estimate", "five");
        Type(page, "Path", "b");

        await SaveAsync(page);

        Assert.Equal("five", _sent!["estimate"]);
        Assert.Contains("Has to be a whole number.", NoteAt(page, "Estimate"));
        Assert.Contains("A path starts with ~/.", NoteAt(page, "Path"));
        Assert.Equal("The item is not valid. Something else.", Text(page.Find("[role=alert]")).Replace("fields.other: ", ""));
        Assert.Equal(("five", "b"), (Field(page, "Estimate").GetAttribute("value"), Field(page, "Path").GetAttribute("value")));
        Assert.Equal("true", Field(page, "Estimate").GetAttribute("aria-invalid"));
        Assert.Null(Field(page, "Title").GetAttribute("aria-invalid"));
        Assert.Single(JSInterop.Invocations["wreq.showMessage"]);
    }

    [Fact]
    public async Task A_saved_edit_closes_the_form_and_shows_the_item()
    {
        Updating(null, () => _project.Set("REQ-1", "title", "New").Change("REQ-1", item => item with { Path = "~/c", Revision = 8 }));
        var page = Edit();
        Type(page, "Title", "New");
        Type(page, "Path", "~/c");
        Type(page, "Estimate", "4");
        Field(page, "Priority").Change("must");

        await SaveAsync(page);

        await Items.Received(1).UpdateAsync("SHOP", _req1, 7, "~/c", _sent!, Arg.Any<CancellationToken>());
        Assert.Equal([new("title", "New"), new("kind", "usability"), new("priority", "must"), new("estimate", 4L), new("text", "Old text")], _sent!);
        Assert.Empty(page.FindAll(".item-form, dialog"));
        Assert.Equal(("New", "Requirement REQ-1 in ~/c"), (page.Find(".details h2").TextContent, Text(page.Find(".where span"))));
        Assert.Equal($"/projects/SHOP?item={_req1}", Address);
    }

    // AC-86
    [Fact]
    public async Task Of_an_approved_item_only_the_path_can_be_changed()
    {
        _project.Change("REQ-1", item => item with { Status = "approved" });
        Updating(null, () => _project.Change("REQ-1", item => item with { Path = "~/c", Revision = 8 }));
        var page = Open($"?item={_req1}");
        Click(page, "Change path");

        Assert.Equal("Change the path of REQ-1", page.Find(".item-form h2").TextContent);
        Assert.Equal(["Path"], Texts(page, ".item-form label").Select(label => label.Split(' ')[0]));
        Type(page, "Path", "~/c");
        await SaveAsync(page);

        await Items.Received(1).UpdateAsync("SHOP", _req1, 7, "~/c", _sent!, Arg.Any<CancellationToken>());
        Assert.Equal([new("title", "Title of REQ-1"), new("kind", "usability"), new("text", "Old text")], _sent!);
        Assert.Empty(page.FindAll(".item-form"));
    }

    [Fact]
    public void Nothing_is_said_about_a_draft() => Assert.Empty(Edit().FindAll(".notice"));

    // AC-30, AC-31
    [Fact]
    public async Task The_same_field_changed_twice_is_decided_by_the_user()
    {
        Updating(_changedElsewhere, ChangeElsewhere);
        var page = Edit();
        Type(page, "Title", "Mine");
        await SaveAsync(page);

        Assert.Equal(("Mine", "Their text"), (Field(page, "Title").GetAttribute("value"), Field(page, "Text").GetAttribute("value")));
        Assert.Equal("Stored in the meantime: Theirs", Text(page.Find($"#{Field(page, "Title").GetAttribute("aria-describedby")}")));
        Assert.Equal("", NoteAt(page, "Text").Trim());
        Assert.Contains("nothing was stored yet", page.Find("[role=alert]").TextContent);
        Assert.Equal(["Save mine over it", "Drop mine, load the stored text", "Cancel"], Texts(page, ".foot button"));

        Updating(null);
        await SaveAsync(page);

        await Items.Received(1).UpdateAsync("SHOP", _req1, 8, "~/b", _sent!, Arg.Any<CancellationToken>());
        Assert.Equal(("Mine", "Their text"), (_sent!["title"], _sent["text"]));
        Assert.Empty(page.FindAll(".item-form"));
    }

    // AC-84
    [Theory]
    [InlineData("obsolete", "item.obsolete", "This item is obsolete now, so what you have typed cannot be saved any more.")]
    [InlineData("in-review", "item.notDraft", "This item is in-review now, so what you have typed can only be saved when it is a draft again.")]
    public async Task An_item_that_is_no_draft_any_more_cannot_be_saved(string status, string code, string notice)
    {
        const string Why = "The reason of the API.";
        Updating(
            new ApiError(ApiErrorKind.Refused, Why, code),
            () => _project.Change("REQ-1", item => item with { Status = status, Revision = 8 }));
        var page = Edit();
        Type(page, "Title", "Mine");

        await SaveAsync(page);

        Assert.Equal(Why, Text(page.Find("[role=alert]")));
        Assert.Equal($"{notice} You can still copy it.", page.Find(".notice").TextContent);
        Assert.Equal("Mine", Field(page, "Title").GetAttribute("value"));
        await Reader.Received(2).ReadAsync("SHOP", Arg.Any<CancellationToken>());
    }

    // REQ-22
    [Fact]
    public async Task The_stored_text_can_be_loaded_instead()
    {
        Updating(_changedElsewhere, ChangeElsewhere);
        var page = Edit();
        Type(page, "Title", "Mine");
        await SaveAsync(page);

        Click(page, "Drop mine, load the stored text");

        Assert.Equal("Theirs", Field(page, "Title").GetAttribute("value"));
        Assert.Empty(page.FindAll("[role=alert], .stored"));
        Assert.Equal(["Save", "Cancel"], Texts(page, ".foot button"));
        Follow(page, "Items", ".tabs");
        Go($"/projects/SHOP?item={_req2}");
        Assert.Equal("Title of REQ-2", page.Find(".details h2").TextContent);
    }

    // AC-32
    [Fact]
    public void Another_item_is_only_selected_after_a_question()
    {
        var page = Edit();
        Type(page, "Title", "Mine");

        Go($"/projects/SHOP?item={_req2}");
        Assert.Equal("Drop your changes?", page.Find("dialog h2").TextContent);
        Assert.Contains("REQ-1", page.Find("dialog p").TextContent);
        Click(page, "Keep editing");

        Assert.Empty(page.FindAll("dialog"));
        Assert.Equal("Mine", Field(page, "Title").GetAttribute("value"));
        Assert.Equal($"/projects/SHOP?item={_req1}", Address);

        Go($"/projects/SHOP?item={_req2}");
        Click(page, "Drop the changes");

        Assert.Equal($"/projects/SHOP?item={_req2}", Address);
        Assert.Equal("Title of REQ-2", page.Find(".details h2").TextContent);
        Assert.Empty(page.FindAll("dialog, .item-form"));
    }

    // AC-32, on the map, which otherwise shows a click at once.
    [Fact]
    public void A_click_on_the_map_selects_nothing_before_the_question_is_answered()
    {
        var page = Edit();
        page.FindAll(".band").Single(band => band.QuerySelector(".name")!.TextContent == "~/a").Click();
        Type(page, "Title", "Mine");

        Box(page, "REQ-2").Click();
        Click(page, "Keep editing");

        Assert.Equal("REQ-1", page.Find("[aria-pressed=true] code").TextContent);
        Assert.Equal(("Mine", $"/projects/SHOP?item={_req1}"), (Field(page, "Title").GetAttribute("value"), Address));

        Box(page, "REQ-2").Click();
        Click(page, "Drop the changes");
        Assert.Equal("REQ-2", page.Find("[aria-pressed=true] code").TextContent);
        Assert.Equal("Title of REQ-2", page.Find(".details h2").TextContent);
    }

    // REQ-23
    [Fact]
    public void Without_changes_nobody_is_asked()
    {
        var page = Edit();
        Go($"/projects/SHOP?item={_req2}");
        Assert.Equal("Title of REQ-2", page.Find(".details h2").TextContent);

        Click(page, "Edit");
        Click(page, "Cancel");
        Assert.Empty(page.FindAll("dialog, .item-form"));
        Assert.Equal("Title of REQ-2", page.Find(".details h2").TextContent);
    }

    [Fact]
    public void Closing_the_form_asks_before_the_text_is_dropped()
    {
        var page = Edit();
        Type(page, "Text", "Mine");

        Click(page, "Cancel");
        Click(page, "Keep editing");
        Assert.Equal("Mine", Field(page, "Text").GetAttribute("value"));

        Click(page, "Cancel");
        Click(page, "Drop the changes");
        Assert.Empty(page.FindAll("dialog, .item-form"));
        Assert.Equal(("Title of REQ-1", $"/projects/SHOP?item={_req1}"), (page.Find(".details h2").TextContent, Address));
    }

    // AC-33
    [Fact]
    public async Task The_view_and_the_search_can_be_changed_beside_the_form()
    {
        var page = Open($"/items?item={_req1}");
        Click(page, "Edit");
        Type(page, "Title", "Mine");

        Follow(page, "Map", ".tabs");
        Assert.Single(page.FindAll(".map"));
        Assert.Equal("Mine", Field(page, "Title").GetAttribute("value"));

        await SearchAsync(page, "REQ-2");
        Assert.Empty(page.FindAll("dialog"));
        Assert.Equal(("Mine", $"/projects/SHOP?q=REQ-2&item={_req1}"), (Field(page, "Title").GetAttribute("value"), Address));
    }

    [Fact]
    public void Another_view_makes_a_wide_form_narrow()
    {
        var page = Edit();
        Click(page, "Full width");

        Follow(page, "Items", ".tabs");

        Assert.DoesNotContain("wide", page.Find(".item-form").ClassList);
        Assert.Single(page.FindAll("table"));
    }

    [Fact]
    public async Task The_form_stays_when_there_was_no_answer()
    {
        Updating(NoAnswer);
        var page = Edit();
        Type(page, "Title", "Mine");

        await SaveAsync(page);

        Assert.Equal("wreq cannot be reached.", Text(page.Find("[role=alert]")));
        Assert.Equal("Mine", Field(page, "Title").GetAttribute("value"));
        Assert.False(page.Find(".foot .main").HasAttribute("disabled"));
    }

    [Fact]
    public async Task An_answer_that_comes_late_does_not_close_the_next_form()
    {
        var answer = new TaskCompletionSource<ApiResult>();
        Items.UpdateAsync(default!, default, default, default!, default!, default).ReturnsForAnyArgs(answer.Task);
        var page = Edit();
        Type(page, "Title", "First");
        var saving = SaveAsync(page);
        Click(page, "Cancel");
        Click(page, "Drop the changes");
        Go($"/projects/SHOP?item={_req2}");
        Click(page, "Edit");
        Type(page, "Title", "Second");

        answer.SetResult(ApiResult.Success);
        await saving;

        Assert.Equal(("Second", $"/projects/SHOP?item={_req2}"), (Field(page, "Title").GetAttribute("value"), Address));
        await Reader.Received(2).ReadAsync("SHOP", Arg.Any<CancellationToken>());
    }

    private static IEnumerable<string> Options(IRenderedComponent<Router> page, string label) =>
        page.FindAll($"#{Field(page, label).Id} option").Select(option => option.TextContent);

    private static IElement Box(IRenderedComponent<Router> page, string number) =>
        page.FindAll(".box").Single(box => box.QuerySelector("code")!.TextContent == number);

    private static Task SaveAsync(IRenderedComponent<Router> page) => page.Find(".item-form form").SubmitAsync();

    private IRenderedComponent<Router> Open(string address) => OpenProject(_project, "/projects/SHOP" + address);

    private IRenderedComponent<Router> Edit()
    {
        var page = Open($"?item={_req1}");
        Click(page, "Edit");
        return page;
    }

    private static ApiError Invalid(Dictionary<string, string[]> fields) => new(ApiErrorKind.Refused, "The item is not valid.", "item.invalid", fields);

    private void Creating(ApiError error) =>
        Items.CreateAsync(default!, default!, default!, default!, default!, default).ReturnsForAnyArgs(call =>
        {
            _sentLinks = call.ArgAt<IReadOnlyDictionary<string, IReadOnlyList<Guid>>>(4);
            return (ApiResult<Item>)error;
        });

    private void Updating(ApiError? error, Action? meanwhile = null) =>
        Items.UpdateAsync(default!, default, default, default!, default!, default).ReturnsForAnyArgs(call =>
        {
            _sent = call.ArgAt<IReadOnlyDictionary<string, object>>(4);
            meanwhile?.Invoke();
            return error ?? ApiResult.Success;
        });

    private void ChangeElsewhere() => _project.Set("REQ-1", "title", "Theirs").Set("REQ-1", "text", "Their text").Change("REQ-1", item => item with { Revision = 8 });
}
