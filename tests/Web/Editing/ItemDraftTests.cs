using System.Text.Json;
using Wreq.Web.Api;
using Wreq.Web.Editing;

namespace Wreq.Web.Tests.Editing;

public sealed class ItemDraftTests
{
    private static readonly ItemType _requirement = SmallProject.Usual.ItemTypes[0];
    private static readonly ItemType _criterion = SmallProject.Usual.ItemTypes[1];
    private static readonly LinkType _verifies = SmallProject.Usual.LinkTypes[0];

    [Fact]
    public void Only_what_is_different_counts_as_changed()
    {
        var draft = ItemDraft.Of(Stored(("text", "Old")), _requirement);
        Assert.False(draft.IsChanged);

        draft["text"] = "New";
        Assert.True(draft.IsChanged);
        draft["text"] = "Old";
        Assert.False(draft.IsChanged);

        draft["rationale"] = "";
        Assert.False(draft.IsChanged);
        draft.Path = "~/b";
        Assert.True(draft.IsChanged);
    }

    [Fact]
    public void A_new_item_is_changed_by_what_is_typed_or_linked()
    {
        var (first, second) = (SmallProject.IdOf("REQ-1"), SmallProject.IdOf("REQ-2"));
        var draft = ItemDraft.New(_criterion, "~", _verifies, first);
        draft.Type = _requirement;
        Assert.False(draft.IsChanged);

        draft.Remove(_verifies, first);
        draft.Add(_verifies, second);
        Assert.True(draft.IsChanged);
        Assert.Equal([second], draft.LinksOf(_verifies));
    }

    // REQ-18
    [Fact]
    public void Another_type_keeps_the_texts_and_sends_only_its_own()
    {
        var draft = ItemDraft.New(_requirement, "~");
        (draft["title"], draft["text"]) = ("Pay", "How to pay");
        draft.Add(SmallProject.Usual.LinkTypes[3], SmallProject.IdOf("REQ-1"));

        draft.Type = _criterion;
        Assert.True(draft.IsChanged);
        Assert.Equal(["title"], draft.Values().Keys);
        Assert.Empty(draft.Links(SmallProject.Usual));

        draft.Type = _requirement;
        Assert.Equal(["title", "text"], draft.Values().Keys);
        Assert.Equal(["derivesFrom"], draft.Links(SmallProject.Usual).Keys);
    }

    [Theory]
    [InlineData("5", 5L)]
    [InlineData(" -3 ", -3L)]
    [InlineData("five", "five")]
    [InlineData("1.5", "1.5")]
    [InlineData("99999999999999999999", "99999999999999999999")]
    [InlineData("  ", null)]
    public void A_whole_number_is_sent_as_one_if_it_is_one(string typed, object? sent)
    {
        var draft = ItemDraft.New(_requirement, "~");
        draft["estimate"] = typed;

        Assert.Equal(sent, draft.Values().GetValueOrDefault("estimate"));
    }

    // REQ-22
    [Theory]
    [InlineData("old", "old", "old", "old", null)]
    [InlineData("old", "mine", "old", "mine", null)]
    [InlineData("old", "old", "theirs", "theirs", null)]
    [InlineData("old", "same", "same", "same", null)]
    [InlineData("old", "mine", "theirs", "mine", "theirs")]
    [InlineData("old", "mine", "", "mine", "")]
    [InlineData("old", "", "theirs", "", "theirs")]
    public void Two_changes_are_compared_with_what_was_there_before(string before, string typed, string stored, string text, string? instead)
    {
        var draft = ItemDraft.Of(Stored(("text", before)), _requirement);
        draft["text"] = typed;

        draft.GoOnFrom(Stored(("text", stored)) with { Revision = 2 });

        Assert.Equal((text, instead), (draft["text"], draft.StoredInstead("text")));
        Assert.Equal(2, draft.Stored!.Revision);
    }

    [Fact]
    public void What_has_to_be_decided_stays_when_the_item_is_changed_once_more()
    {
        var draft = ItemDraft.Of(Stored(("text", "old")) with { Path = "~/old" }, _requirement);
        (draft["text"], draft.Path) = ("mine", "~/mine");

        draft.GoOnFrom(Stored(("text", "theirs")) with { Path = "~/theirs" });
        draft.GoOnFrom(Stored(("text", "theirs"), ("rationale", "new")) with { Path = "~/theirs" });
        Assert.Equal(("mine", "theirs", "new"), (draft["text"], draft.StoredInstead("text"), draft["rationale"]));
        Assert.Equal(("~/mine", "~/theirs"), (draft.Path, draft.StoredPathInstead));

        // And it is settled when both say the same in the end.
        draft.GoOnFrom(Stored(("text", "mine")) with { Path = "~/mine" });
        Assert.Equal((null, null, false), (draft.StoredInstead("text"), draft.StoredPathInstead, draft.IsChanged));
    }

    [Fact]
    public void What_was_typed_can_be_dropped()
    {
        var draft = ItemDraft.Of(Stored(("text", "old")), _requirement);
        (draft["text"], draft.Path) = ("mine", "~/mine");
        draft.GoOnFrom(Stored(("text", "theirs")) with { Path = "~/theirs" });

        draft.StartAgain();

        Assert.Equal(("theirs", "~/theirs", false), (draft["text"], draft.Path, draft.IsChanged));
        Assert.Equal((null, null), (draft.StoredInstead("text"), draft.StoredPathInstead));
    }

    // REQ-21 and its examples
    [Theory]
    [InlineData("draft", true, 1, null)]
    [InlineData("approved", false, 0, "This item is approved. Changing its fields creates version 3 as draft. Changing only the path does not.")]
    [InlineData("approved", false, 1, "This item is approved. Changing its fields creates version 3 as draft and flags 1 link to it as suspect. Changing only the path does not.")]
    [InlineData("in-review", false, 2, "This item is in-review. Changing its fields creates version 3 as draft and flags 2 links to it as suspect. Changing only the path does not.")]
    [InlineData("draft", false, 0, "This item is draft again. Changing its fields creates version 3 as draft. Changing only the path does not.")]
    public void What_saving_causes_is_said_before(string status, bool isOpen, int links, string? consequence)
    {
        var workflow = SmallProject.Usual with { LinkTypes = [.. SmallProject.Usual.LinkTypes, new("mentions", "screen", "requirement", SuspectOnChange: false, Required: false)] };
        var project = new SmallProject(workflow).With("~", "REQ-1", "AC-1", "AC-2", "AC-3", "SCR-1")
            .Change("REQ-1", item => item with { Status = status, Version = 2, VersionOpen = isOpen })
            .Link("verifies", "AC-3", "REQ-1", suspect: true).Link("mentions", "SCR-1", "REQ-1");
        for (var i = 1; i <= links; i++)
        {
            project.Link("verifies", $"AC-{i}", "REQ-1");
        }

        var content = project.Read();

        Assert.Equal(consequence, ItemDraft.Of(content.Items[0], _requirement).Consequence(content));
        Assert.Null(ItemDraft.New(_requirement, "~").Consequence(content));
    }

    private static Item Stored(params (string Name, string Text)[] fields) =>
        new(SmallProject.IdOf("REQ-1"), "REQ-1", "requirement", "~/a", 1, true, 1, "draft",
            fields.Where(field => field.Text != "").ToDictionary(field => field.Name, field => JsonSerializer.SerializeToElement(field.Text)), DateTime.UnixEpoch);
}
