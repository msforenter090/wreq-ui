using System.Net;
using System.Text.Json;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Wreq.Web.Api;
using Wreq.Web.Components;
using static Wreq.Web.Tests.TestData;

namespace Wreq.Web.Tests.Components;

/// <summary>Creating and changing items, through the pages and the router, with the API mocked.</summary>
public class EditingTests : BunitContext
{
    private readonly IWreqApi _api = Substitute.For<IWreqApi>();
    private readonly Item _requirement = Item("requirement", "Search items", "~/items", ("kind", "functional"), ("text", "Find **items**.")) with { Revision = 3 };
    private readonly Item _other = Item("requirement", "Fast reads", "~/speed");
    private readonly Item _criterion = Item("acceptanceCriterion", "By path", "~/items");
    private readonly Link _verifies;

    public EditingTests()
    {
        this.AddSignedInUser();
        Services.AddSingleton(_api);
        _verifies = Link("verifies", _criterion, _requirement);
        _api.GetWorkflowAsync("WREQ", Arg.Any<CancellationToken>()).Returns(Workflow);
        _api.GetLinksAsync("WREQ", Arg.Any<CancellationToken>()).Returns([_verifies]);
        Store(_requirement, _other, _criterion);
    }

    private NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();

    [Fact]
    public async Task An_item_is_edited_in_a_form_made_from_its_type()
    {
        var page = Open($"/projects/WREQ/items?item={_requirement.Id}");
        page.Find(".edit").Click();
        Assert.Equal("Edit requirement", page.Find(".editing h2").TextContent);
        Assert.Equal(["Title (required)", "Kind (required)", "Estimate", "Text", "Path (required)"], page.FindAll(".field label").Select(l => l.TextContent));
        Assert.Equal(["", "functional", "constraint"], page.FindAll("#field-kind option").Select(o => o.GetAttribute("value")));
        Assert.Equal("A whole number, 0 or more", page.Find(".hint").TextContent);
        Assert.Equal(["~/items", "~/speed"], page.FindAll("#item-paths option").Select(o => o.GetAttribute("value")));

        page.Find("#field-title").Input("Search all items");
        page.Find("#field-kind").Change("constraint");
        page.Find("#field-estimate").Input("5");
        page.Find("#item-path").Input("~/search");
        var saved = _requirement with { Revision = 4, Path = "~/search", Fields = Fields(("title", "Search all items")) };
        ItemChange? sent = null;
        _api.UpdateItemAsync("WREQ", _requirement.Id, Arg.Do<ItemChange>(c => sent = c), Arg.Any<CancellationToken>()).Returns(saved);
        Store(saved, _other, _criterion);
        Button(page, "Save").Click();

        await _api.Received(1).UpdateItemAsync("WREQ", _requirement.Id, Arg.Any<ItemChange>(), Arg.Any<CancellationToken>());
        Assert.Equal((3, "~/search"), (sent!.Revision, sent.Path));
        Assert.Equal<object>(["Search all items", "constraint", 5L, "Find **items**."], sent.Fields.Values);
        await _api.Received(2).GetItemsAsync("WREQ", Arg.Any<CancellationToken>()); // read again after saving
        Assert.Equal("Search all items", page.Find(".panel h2").TextContent);
        Assert.Empty(page.FindAll(".editing"));
    }

    [Fact]
    public void Markdown_can_be_previewed_without_running_html()
    {
        var page = OpenForm(_requirement);

        page.Find("#field-text").Input("**Bold** <script>alert(1)</script>");
        Button(page, "Preview").Click();
        Assert.Equal("Bold", page.Find(".preview strong").TextContent);
        Assert.Empty(page.FindAll(".preview script"));

        Button(page, "Preview").Click();
        Assert.Equal("**Bold** <script>alert(1)</script>", page.Find("#field-text").GetAttribute("value"));
    }

    [Fact]
    public void A_document_is_written_in_full_width_beside_a_live_preview()
    {
        var plan = Item("testPlan", "Test plan", "~/docs", ("content", "Find faults."));
        Store(_requirement, plan);

        var page = OpenForm(plan);

        Assert.Empty(page.FindAll(".list")); // the form has the whole page
        Assert.Empty(page.FindAll(".editing .label .link")); // and needs no button to switch to the preview
        page.Find("#field-content").Input("## Costs\n\n<script>alert(1)</script>");
        Assert.Equal("Costs", page.Find(".beside .preview h2").TextContent);
        Assert.Empty(page.FindAll(".preview script"));
    }

    [Fact]
    public void The_form_can_be_made_wide_and_narrow_without_losing_text()
    {
        var page = OpenForm(_requirement);
        Assert.NotEmpty(page.FindAll(".list"));
        page.Find("#field-title").Input("My title");

        Button(page, "Full width").Click();
        Assert.Empty(page.FindAll(".list"));
        Assert.Equal("My title", page.Find("#field-title").GetAttribute("value"));
        page.Find("#field-text").Input("My text");

        Button(page, "Full width").Click();
        Assert.NotEmpty(page.FindAll(".list"));
        Assert.Equal(("My title", "My text"), (page.Find("#field-title").GetAttribute("value"), page.Find("#field-text").GetAttribute("value")));

        Button(page, "Full width").Click();
        Navigation.NavigateTo($"/projects/WREQ?item={_requirement.Id}"); // the user wants to see the map now
        Assert.NotEmpty(page.FindAll(".sheet"));
        Assert.Equal("My title", page.Find("#field-title").GetAttribute("value"));
    }

    [Fact]
    public void What_is_edited_while_reading_is_wide_and_can_be_read_again_afterwards()
    {
        var page = Open($"/projects/WREQ/read?item={_requirement.Id}");
        page.Find(".edit").Click();
        Assert.NotEmpty(page.FindAll(".beside"));
        Assert.Empty(page.FindAll(".reader"));

        page.Find("#field-text").Input("New **text**");
        var saved = _requirement with { Revision = 4, Fields = Fields(("title", "Search items"), ("text", "New **text**")) };
        _api.UpdateItemAsync("WREQ", _requirement.Id, Arg.Any<ItemChange>(), Arg.Any<CancellationToken>()).Returns(saved);
        Store(saved, _other, _criterion);
        Button(page, "Save").Click();

        Assert.Equal("text", page.Find(".reader .markdown strong").TextContent);
    }

    [Fact]
    public async Task Refused_values_are_shown_at_their_field_and_the_text_stays()
    {
        _api.UpdateItemAsync("WREQ", _requirement.Id, Arg.Any<ItemChange>(), Arg.Any<CancellationToken>()).ThrowsAsync(
            new WreqApiException("The item is not valid.", HttpStatusCode.BadRequest)
            {
                Errors = new Dictionary<string, string[]> { ["fields.estimate"] = ["Must be a whole number."], ["path"] = ["Too long."], ["other"] = ["Strange."] },
            });
        var page = OpenForm(_requirement);

        page.Find("#field-estimate").Input("five");
        Button(page, "Save").Click();

        Assert.Equal("Must be a whole number.", page.Find("#field-estimate-errors").TextContent.Trim());
        Assert.Equal("field-estimate-errors", page.Find("#field-estimate").GetAttribute("aria-describedby"));
        Assert.Equal(["Not saved. The item is not valid.", "other: Strange."], page.FindAll(".actions .bad p").Select(p => p.TextContent));
        Assert.Contains(page.FindAll(".field .bad p"), p => p.TextContent == "Too long.");
        Assert.Equal("five", page.Find("#field-estimate").GetAttribute("value"));
        await _api.DidNotReceive().GetItemAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_change_elsewhere_is_shown_before_anything_is_replaced()
    {
        var stored = _requirement with { Revision = 5, Version = 2, Fields = Fields(("title", "Their title"), ("kind", "constraint"), ("text", "Their text")) };
        _api.UpdateItemAsync("WREQ", _requirement.Id, Arg.Is<ItemChange>(c => c.Revision == 3), Arg.Any<CancellationToken>()).ThrowsAsync(Conflict("item.staleRevision"));
        _api.UpdateItemAsync("WREQ", _requirement.Id, Arg.Is<ItemChange>(c => c.Revision == 5), Arg.Any<CancellationToken>()).Returns(stored);
        _api.GetItemAsync("WREQ", _requirement.Id, Arg.Any<CancellationToken>()).Returns(stored);
        var page = OpenForm(_requirement);
        page.Find("#field-title").Input("My title");

        Button(page, "Save").Click();

        Assert.Contains("now version 2, draft", page.Find(".notice").TextContent, StringComparison.Ordinal);
        Assert.Equal("Their title", Assert.Single(page.FindAll(".stored pre")).TextContent);
        Assert.Equal("My title", page.Find("#field-title").GetAttribute("value"));
        Assert.Equal("Their text", page.Find("#field-text").GetAttribute("value")); // not touched here, so theirs stays

        Button(page, "Save mine over it").Click();
        await _api.Received(1).UpdateItemAsync(
            "WREQ", _requirement.Id,
            Arg.Is<ItemChange>(c => c.Revision == 5 && c.Fields["title"].Equals("My title") && c.Fields["text"].Equals("Their text")),
            Arg.Any<CancellationToken>());
        Assert.Empty(page.FindAll(".editing"));
    }

    [Fact]
    public void The_stored_text_can_be_loaded_instead()
    {
        _api.UpdateItemAsync("WREQ", _requirement.Id, Arg.Any<ItemChange>(), Arg.Any<CancellationToken>()).ThrowsAsync(Conflict("item.concurrentUpdate"));
        _api.GetItemAsync("WREQ", _requirement.Id, Arg.Any<CancellationToken>()).Returns(_requirement with { Revision = 5, Fields = Fields(("title", "Their title")) });
        var page = OpenForm(_requirement);
        page.Find("#field-title").Input("My title");
        Button(page, "Save").Click();

        Button(page, "Drop mine, load the stored text").Click();

        Assert.Equal("Their title", page.Find("#field-title").GetAttribute("value"));
        Assert.Empty(page.FindAll(".notice"));
        Button(page, "Cancel").Click(); // nothing to lose, so no question
        Assert.Empty(page.FindAll(".editing"));
    }

    [Fact]
    public void An_approved_item_says_what_saving_does()
    {
        var approved = _requirement with { Status = "approved", Version = 2 };
        Store(approved, _other, _criterion);
        Assert.Equal(
            "This item is approved. Changing its fields creates version 3 as draft and flags 1 link to it as suspect. Changing only the path does not.",
            OpenForm(approved).Find(".notice").TextContent);

        Store(_requirement, _other, _criterion);
        Assert.Empty(OpenForm(_requirement).FindAll(".notice"));
    }

    [Fact]
    public async Task The_status_is_saved_at_once()
    {
        var page = Open($"/projects/WREQ/items?item={_requirement.Id}");
        Assert.Equal(["draft", "approved", "obsolete"], page.FindAll("#status option").Select(o => o.TextContent));

        _api.SetStatusAsync("WREQ", _requirement.Id, Arg.Any<StatusChange>(), Arg.Any<CancellationToken>()).Returns(_requirement);
        Store(_requirement with { Status = "approved", Revision = 4 }, _other, _criterion);
        page.Find("#status").Change("approved");

        await _api.Received(1).SetStatusAsync("WREQ", _requirement.Id, new StatusChange(3, "approved"), Arg.Any<CancellationToken>());
        Assert.Equal("approved", page.Find("#status").GetAttribute("value"));
    }

    [Fact]
    public async Task A_refused_status_shows_the_current_state_and_why()
    {
        var page = Open($"/projects/WREQ/items?item={_requirement.Id}");
        _api.SetStatusAsync("WREQ", _requirement.Id, Arg.Any<StatusChange>(), Arg.Any<CancellationToken>()).ThrowsAsync(Conflict("item.staleRevision"));
        Store(_requirement with { Status = "obsolete", Revision = 4 }, _other, _criterion);

        page.Find("#status").Change("approved");

        Assert.Contains("changed elsewhere", page.Find(".panel [role=alert]").TextContent, StringComparison.Ordinal);
        Assert.Equal("obsolete", page.Find("#status").GetAttribute("value"));

        _api.SetStatusAsync("WREQ", _requirement.Id, Arg.Any<StatusChange>(), Arg.Any<CancellationToken>()).ThrowsAsync(new WreqApiException("Cannot reach the wreq API."));
        page.Find("#status").Change("approved");
        Assert.Equal("Cannot reach the wreq API.", page.Find(".panel [role=alert]").TextContent);
        await _api.Received(2).GetItemsAsync("WREQ", Arg.Any<CancellationToken>()); // nothing to read when there is no answer
    }

    [Fact]
    public async Task A_new_item_starts_with_the_filters_and_is_selected_when_created()
    {
        var page = Open("/projects/WREQ/items?path=~/speed&type=acceptanceCriterion");
        Button(page, "New item").Click();
        Assert.True(Button(page, "New item").HasAttribute("disabled"));
        Assert.Equal(("acceptanceCriterion", "~/speed"), (page.Find("#item-type").GetAttribute("value"), page.Find("#item-path").GetAttribute("value")));

        page.Find("#field-title").Input("Found fast");
        page.Find("#item-type").Change("requirement");
        page.Find("#item-type").Change("acceptanceCriterion");
        page.Find(".picker input").Input("READS");
        page.Find(".picker button").Click();
        Assert.Equal("Fast reads", page.Find(".chosen span").TextContent);
        page.Find(".picker input").Input("reads");
        Assert.Contains("Nothing found", page.Find(".picker").TextContent, StringComparison.Ordinal); // it is linked already

        var created = Item("acceptanceCriterion", "Found fast", "~/speed");
        NewItem? sent = null;
        _api.CreateItemAsync("WREQ", Arg.Do<NewItem>(i => sent = i), Arg.Any<CancellationToken>()).Returns(created);
        Store(_requirement, _other, _criterion, created);
        Button(page, "Create").Click();

        await _api.Received(1).CreateItemAsync("WREQ", Arg.Any<NewItem>(), Arg.Any<CancellationToken>());
        Assert.Equal(("acceptanceCriterion", "~/speed"), (sent!.Type, sent.Path));
        Assert.Equal<object>(["Found fast"], sent.Fields.Values);
        Assert.Equal([_other.Id], Assert.Single(sent.Links).Value);
        Assert.Contains($"item={created.Id}", Navigation.Uri, StringComparison.Ordinal);
        Assert.Equal("Found fast", page.Find(".panel h2").TextContent);
    }

    [Fact]
    public void An_empty_project_gets_its_first_item_at_the_root()
    {
        Store();
        _api.GetLinksAsync("WREQ", Arg.Any<CancellationToken>()).Returns([]);
        var page = Open("/projects/WREQ");

        Button(page, "New item").Click();

        Assert.Equal(("requirement", "~"), (page.Find("#item-type").GetAttribute("value"), page.Find("#item-path").GetAttribute("value")));
        Assert.Equal(["Type", "Title (required)"], page.FindAll(".field label").Take(2).Select(l => l.TextContent));
        Assert.Equal("Derived from", page.Find("strong.label").TextContent);
    }

    [Fact]
    public async Task A_criterion_is_added_to_a_requirement_together_with_its_link()
    {
        var page = Open($"/projects/WREQ?item={_requirement.Id}");
        Assert.Equal(
            ["Add acceptance criterion", "Add derived requirement", "Derive from another requirement"],
            page.FindAll(".add button").Select(b => b.TextContent));

        Button(page, "Add acceptance criterion").Click();
        Assert.Equal("New acceptance criterion", page.Find(".editing h2").TextContent);
        Assert.Empty(page.FindAll("#item-type"));
        Assert.Equal("Search items", page.Find(".chosen span").TextContent);

        _api.CreateItemAsync("WREQ", Arg.Any<NewItem>(), Arg.Any<CancellationToken>()).ThrowsAsync(new WreqApiException("The item is not valid.", HttpStatusCode.BadRequest)
        {
            Errors = new Dictionary<string, string[]> { ["links.verifies[0]"] = ["Does not exist."] },
        });
        page.Find("#field-title").Input("By title");
        Button(page, "Create").Click();

        await _api.Received(1).CreateItemAsync(
            "WREQ", Arg.Is<NewItem>(i => i.Type == "acceptanceCriterion" && i.Path == "~/items" && i.Links["verifies"].Single() == _requirement.Id), Arg.Any<CancellationToken>());
        Assert.Equal("Does not exist.", page.Find(".field .bad p").TextContent);
        Assert.Single(page.FindAll(".actions .bad p"));
    }

    [Fact]
    public async Task An_existing_item_is_linked_to_another_one()
    {
        var page = Open($"/projects/WREQ/items?item={_requirement.Id}");
        Button(page, "Derive from another requirement").Click();
        page.Find(".picker input").Input("s");
        Assert.Equal(["Fast reads ~/speed"], page.FindAll(".picker button").Select(b => b.TextContent)); // not itself, and no criteria

        page.Find(".picker button").Click();

        await _api.Received(1).CreateLinkAsync("WREQ", new NewLink("derivesFrom", _requirement.Id, _other.Id), Arg.Any<CancellationToken>());
        await _api.Received(2).GetLinksAsync("WREQ", Arg.Any<CancellationToken>());
        Assert.Empty(page.FindAll(".picker"));
    }

    [Fact]
    public async Task Removing_a_link_asks_first_and_explains_when_it_is_the_last_one()
    {
        var page = Open($"/projects/WREQ/items?item={_requirement.Id}");
        page.Find(".linked .remove").Click();
        Button(page, "Keep it").Click();
        await _api.DidNotReceive().RemoveLinkAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());

        _api.RemoveLinkAsync("WREQ", _verifies.Id, Arg.Any<CancellationToken>()).ThrowsAsync(Conflict("link.required"));
        page.Find(".linked .remove").Click();
        Button(page, "Remove link").Click();

        await _api.Received(1).RemoveLinkAsync("WREQ", _verifies.Id, Arg.Any<CancellationToken>());
        Assert.Equal(
            "Not removed: this is the last link that says what the acceptance criterion verifies, and it needs one. Add another one first.",
            page.Find(".panel [role=alert]").TextContent);
    }

    [Fact]
    public void Unsaved_text_is_kept_until_the_user_discards_it()
    {
        var page = OpenForm(_requirement);
        page.Find("#field-title").Input("My title");

        page.FindAll(".row")[1].Click(); // another item
        Assert.Contains("not saved", page.Find(".actions [role=alert]").TextContent, StringComparison.Ordinal);
        Assert.Contains($"item={_requirement.Id}", Navigation.Uri, StringComparison.Ordinal);

        Button(page, "Keep editing").Click();
        Assert.Equal("My title", page.Find("#field-title").GetAttribute("value"));

        Navigation.NavigateTo($"/projects/WREQ?item={_requirement.Id}"); // another view of the same item
        Assert.NotEmpty(page.FindAll(".sheet"));
        Assert.Equal("My title", page.Find("#field-title").GetAttribute("value"));

        Button(page, "Cancel").Click();
        Button(page, "Discard them").Click();
        Assert.Equal("Search items", page.Find(".panel h2").TextContent);
    }

    [Fact]
    public void After_discarding_the_page_goes_where_the_user_wanted()
    {
        var page = OpenForm(_requirement);
        page.Find("#field-title").Input("My title");
        page.FindAll(".row")[1].Click();

        Button(page, "Discard them").Click();

        Assert.Equal("Fast reads", page.Find(".panel h2").TextContent);
        page.Find(".edit").Click();
        page.FindAll(".row")[0].Click(); // nothing typed, so no question
        Assert.Equal("Search items", page.Find(".panel h2").TextContent);
        Assert.Empty(page.FindAll(".editing"));
    }

    private static WreqApiException Conflict(string code) => new("In the API's words.", HttpStatusCode.Conflict) { Code = code };

    private static Dictionary<string, JsonElement> Fields(params (string Name, object Value)[] fields) =>
        fields.ToDictionary(f => f.Name, f => JsonSerializer.SerializeToElement(f.Value));

    private static IElement Button(IRenderedComponent<Routes> page, string text) => page.FindAll("button").Single(b => b.TextContent.Trim() == text);

    private void Store(params Item[] items) => _api.GetItemsAsync("WREQ", Arg.Any<CancellationToken>()).Returns(items);

    private IRenderedComponent<Routes> OpenForm(Item item)
    {
        var page = Open($"/projects/WREQ/items?item={item.Id}");
        page.Find(".edit").Click();
        return page;
    }

    private IRenderedComponent<Routes> Open(string address)
    {
        Navigation.NavigateTo(address);
        return Render<Routes>();
    }
}
