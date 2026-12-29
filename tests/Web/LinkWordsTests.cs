using Wreq.Web.Api;

namespace Wreq.Web.Tests;

public class LinkWordsTests
{
    private static readonly LinkType Verifies = new("verifies", "acceptanceCriterion", "requirement", true, true);
    private static readonly LinkType Derives = new("derivesFrom", "requirement", "requirement", false, true);
    private static readonly LinkType Blocks = new("blocks", "requirement", "requirement", false, false);

    [Fact]
    public void Buttons_say_what_they_add()
    {
        LinkType[] all = [Verifies, Derives, Blocks];

        Assert.Equal(
            ["Add acceptance criterion", "Add derived requirement", "Add requirement (blocks this)"],
            all.Select(l => LinkWords.AddItem(l, all)));
        Assert.Equal(
            ["Verifies another requirement", "Derive from another requirement", "Blocks another requirement"],
            all.Select(LinkWords.AddLink));
    }

    [Fact]
    public void Two_links_between_the_same_types_are_told_apart()
    {
        var refines = Verifies with { Name = "refines" };

        Assert.Equal("Add acceptance criterion (refines this)", LinkWords.AddItem(refines, [Verifies, refines]));
    }
}
