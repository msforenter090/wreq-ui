using Wreq.Web.Api;
using Wreq.Web.Projects;

namespace Wreq.Web.Tests.Projects;

public sealed class RelationTests
{
    [Fact]
    public void An_item_can_be_at_both_ends()
    {
        var relations = Relation.Of(SmallProject.Usual, "requirement").ToList();

        Assert.Equal(["Derived from", "Verifies this", "Implements this", "Derived from this"], relations.Select(relation => relation.Name));
        Assert.Equal(["requirement", "acceptanceCriterion", "screen", "requirement"], relations.Select(relation => relation.OtherType));
        Assert.Empty(Relation.Of(SmallProject.Usual, "decision"));
    }

    // REQ-24 and its examples
    [Theory]
    [InlineData("a>b", "a type")]
    [InlineData("a>b a>c", "a type")]
    [InlineData("a>b a>b", "a type (link0)")]
    [InlineData("a>a", "a type (link0)")]
    public void A_new_item_has_the_name_of_its_type_if_that_is_clear(string links, string name)
    {
        var workflow = SmallProject.WorkflowOf(
            [], [.. links.Split(' ').Index().Select(link => new LinkType($"link{link.Index}", link.Item[0] + "Type", link.Item[2] + "Type", true, false))]);

        Assert.Equal(name, Relation.NameOfNew(workflow.LinkTypes[0], workflow));
    }

    [Fact]
    public void Derived_items_are_called_so() =>
        Assert.Equal("derived requirement", Relation.NameOfNew(SmallProject.Usual.LinkTypes[3], SmallProject.Usual));
}
