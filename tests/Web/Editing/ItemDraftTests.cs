using System.Text.Json;
using Wreq.Web.Api;
using Wreq.Web.Editing;
using static Wreq.Web.Tests.TestData;

namespace Wreq.Web.Tests.Editing;

public class ItemDraftTests
{
    private static readonly ItemType Requirement = Workflow.Definition.ItemTypes[0];
    private static readonly LinkType Verifies = Workflow.Definition.LinkTypes[0];

    [Fact]
    public void Fields_are_sent_as_the_api_expects_them()
    {
        var item = Item("requirement", "Search", "~/a", ("kind", "functional"), ("estimate", 3), ("text", "Old")) with { Revision = 7 };
        var draft = ItemDraft.Edit(Requirement, item);

        draft["title"] = "Search items";
        draft["estimate"] = " 5 ";
        draft["text"] = "  ";
        draft.Path = " ~/b ";

        var change = draft.ToChange();
        Assert.Equal((7, "~/b"), (change.Revision, change.Path));
        Assert.Equal<object>(["Search items", "functional", 5L], change.Fields.Values); // blank text is left out, which clears the field
        Assert.Equal(["title", "kind", "estimate"], change.Fields.Keys);

        draft["estimate"] = "five";
        Assert.Equal("five", draft.ToChange().Fields["estimate"]); // the API says what is wrong with it
    }

    [Fact]
    public void Only_a_real_difference_counts_as_a_change()
    {
        var draft = ItemDraft.Edit(Requirement, Item("requirement", "Search"));
        Assert.False(draft.IsChanged);

        draft["text"] = " ";
        Assert.False(draft.IsChanged); // the same as no text
        draft["title"] = "Find";
        Assert.True(draft.IsChanged);
        draft["title"] = "Search";
        draft.Path = "~/b";
        Assert.True(draft.IsChanged);
    }

    [Fact]
    public void A_new_item_that_starts_with_a_link_is_unchanged_until_something_is_entered()
    {
        var (first, second) = (Guid.NewGuid(), Guid.NewGuid());
        var draft = ItemDraft.NewLinked(Workflow.Definition.ItemTypes[1], "~/a", Verifies, first);
        Assert.False(draft.IsChanged);

        draft.AddLink("verifies", second);
        draft.AddLink("verifies", second);
        Assert.True(draft.IsChanged);
        Assert.Equal([first, second], draft.ToNewItem().Links["verifies"]);

        draft.RemoveLink("verifies", first);
        draft.RemoveLink("verifies", second);
        Assert.Empty(draft.ToNewItem().Links);
    }

    [Fact]
    public void Another_type_keeps_the_text_both_types_have()
    {
        var draft = ItemDraft.New(Requirement, "~/a");
        (draft["title"], draft["kind"], draft["text"]) = ("Search", "functional", "Text");
        draft.AddLink("derivesFrom", Guid.NewGuid());

        draft.ChangeType(Type("decision", "ADR", Field("title", "string", true), Field("kind", "enum") with { Values = ["process"] }));

        var item = draft.ToNewItem();
        Assert.Equal("decision", item.Type);
        Assert.Equal(["title"], item.Fields.Keys);
        Assert.Empty(item.Links);
    }

    [Fact]
    public void After_a_change_elsewhere_only_what_the_user_changed_replaces_it()
    {
        var item = Item("requirement", "Search", "~/a", ("kind", "functional"), ("text", "Old"));
        var draft = ItemDraft.Edit(Requirement, item);
        draft["title"] = "My title";
        draft["estimate"] = "2";
        var stored = Item("requirement", "Their title", "~/moved", ("kind", "constraint"), ("text", "Theirs")) with { Id = item.Id, Revision = 4 };

        draft.Rebase(stored);

        Assert.True(draft.IsConflict);
        Assert.Equal(["title"], draft.Conflicts); // the estimate was changed here only, and the kind and text there only
        Assert.False(draft.IsPathConflict);
        var change = draft.ToChange();
        Assert.Equal((4, "~/moved"), (change.Revision, change.Path));
        Assert.Equal<object>(["My title", "constraint", 2L, "Theirs"], change.Fields.Values);

        draft.Rebase(stored with { Revision = 5, Path = "~/again" });
        Assert.Equal(["title"], draft.Conflicts); // still to be decided

        draft.Load(stored);
        Assert.False(draft.IsConflict || draft.IsChanged || draft.Conflicts.Count > 0);
        Assert.Equal("Their title", draft["title"]);
    }

    [Fact]
    public void The_same_change_on_both_sides_is_no_conflict_and_a_different_path_is()
    {
        var item = Item("requirement", "Search");
        var draft = ItemDraft.Edit(Requirement, item);
        draft["title"] = "Find";
        draft.Path = "~/mine";

        draft.Rebase(item with
        {
            Path = "~/theirs",
            Fields = new Dictionary<string, JsonElement> { ["title"] = JsonSerializer.SerializeToElement("Find") },
        });

        Assert.Empty(draft.Conflicts);
        Assert.True(draft.IsPathConflict);
        Assert.Equal("~/mine", draft.Path);
    }
}
