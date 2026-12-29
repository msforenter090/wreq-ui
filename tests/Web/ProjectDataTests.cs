using Wreq.Web.Api;
using static Wreq.Web.Tests.TestData;

namespace Wreq.Web.Tests;

public class ProjectDataTests
{
    [Fact]
    public void Columns_follow_the_links_between_item_types()
    {
        var data = Data([]);

        Assert.Equal([0, 1, 2, 0], Workflow.Definition.ItemTypes.Select(t => data.Column(t.Name)));
    }

    [Fact]
    public void A_circle_of_link_types_does_not_hang()
    {
        var definition = Workflow.Definition with
        {
            LinkTypes = [.. Workflow.Definition.LinkTypes, new LinkType("blocks", "requirement", "behavioralTest", false, false)],
        };

        var data = new ProjectData("WREQ", Workflow with { Definition = definition }, [], []);

        Assert.InRange(data.Column("requirement"), 0, 2);
    }

    [Fact]
    public void Children_and_parents_ignore_links_within_a_type()
    {
        var (first, second, criterion) = (Item("requirement", "1"), Item("requirement", "2"), Item("acceptanceCriterion", "c"));
        var data = Data([first, second, criterion], Link("verifies", criterion, first), Link("derivesFrom", second, first));

        Assert.Equal([criterion], data.Children(first));
        Assert.Equal([first], data.Parents(criterion));
        Assert.Empty(data.Parents(second));
    }

    [Fact]
    public void Missing_types_are_reported_for_the_start_of_the_chain_only()
    {
        var (covered, uncovered) = (Item("requirement", "1"), Item("requirement", "2"));
        var (criterion, plan) = (Item("acceptanceCriterion", "c"), Item("testPlan", "p"));
        var data = Data([covered, uncovered, criterion, plan], Link("verifies", criterion, covered));

        Assert.Empty(data.MissingTypes(covered));
        Assert.Equal(["acceptanceCriterion"], data.MissingTypes(uncovered));
        Assert.Empty(data.MissingTypes(criterion));
        Assert.Empty(data.MissingTypes(plan));
    }

    [Fact]
    public void A_link_to_an_unknown_item_is_left_out()
    {
        var (requirement, criterion) = (Item("requirement", "1"), Item("acceptanceCriterion", "c"));

        Assert.Empty(Data([requirement], Link("verifies", criterion, requirement)).Links);
    }

    [Theory]
    [InlineData("SEARCH", true)]
    [InlineData(" by kind ", true)]
    [InlineData("", true)]
    [InlineData("nothing", false)]
    public void Matches_looks_in_all_text_fields(string search, bool expected) =>
        Assert.Equal(expected, ProjectData.Matches(Item("requirement", "Search items", "~/a", ("text", "Find items by kind.")), search));

    [Fact]
    public void Words_splits_an_identifier() => Assert.Equal("Acceptance criterion", ProjectData.Words("acceptanceCriterion"));
}
