using Wreq.Web.Api;

namespace Wreq.Web.Tests.Projects;

public sealed class ProjectContentTests
{
    // AC-14
    [Fact]
    public void What_is_missing_follows_from_the_workflow()
    {
        var content = new SmallProject().With("~", "REQ-1", "REQ-2", "REQ-3", "AC-1", "SCR-1", "ADR-1")
            .Link("verifies", "AC-1", "REQ-1").Link("implements", "SCR-1", "REQ-2").Link("derivesFrom", "REQ-1", "REQ-3").Read();

        Assert.Equal("No acceptance criterion or screen", content.MissingAt(content[SmallProject.IdOf("REQ-3")]));
        Assert.All(["REQ-1", "REQ-2", "AC-1", "SCR-1", "ADR-1"], number => Assert.Null(content.MissingAt(content[SmallProject.IdOf(number)])));
    }

    [Theory]
    [InlineData("b>a", "No b type")]
    [InlineData("c>a b>a b>a", "No b type or c type")]
    [InlineData("d>a b>a c>a", "No b type, c type or d type")]
    [InlineData("a>a", null)]
    // In a circle, the column on the map says where the chain starts.
    [InlineData("a>b b>c c>a", null)]
    [InlineData("b>a a>b", "No b type")]
    public void Every_type_that_can_link_to_the_item_is_named_once(string links, string? missing)
    {
        var workflow = SmallProject.WorkflowOf(
            [SmallProject.Type("a", "A"), SmallProject.Type("bType", "B"), SmallProject.Type("cType", "C"), SmallProject.Type("dType", "D")],
            [.. links.Split(' ').Index().Select(link => new LinkType($"link{link.Index}", NameOf(link.Item[0]), NameOf(link.Item[2]), SuspectOnChange: true, Required: false))]);
        var content = new SmallProject(workflow).With("~", "A-1").Read();

        Assert.Equal(missing, content.MissingAt(content.Items[0]));

        static string NameOf(char letter) => letter == 'a' ? "a" : letter + "Type";
    }

    [Fact]
    public void Suspect_links_are_counted_at_both_ends()
    {
        var content = new SmallProject().With("~", "REQ-1", "AC-1", "AC-2", "BT-1")
            .Link("verifies", "AC-1", "REQ-1", suspect: true).Link("verifies", "AC-2", "REQ-1").Link("tests", "BT-1", "AC-1", suspect: true)
            .Link("derivesFrom", "REQ-1", "REQ-1", suspect: true).Read();

        Assert.Equal([2, 2, 0, 1], content.Items.Select(content.CountSuspectLinks));
    }

    [Fact]
    public void The_texts_of_an_item_are_in_the_order_of_the_workflow()
    {
        var content = new SmallProject().With("~", "REQ-1").Set("REQ-1", "rationale", "Why").Set("REQ-1", "estimate", 3).Set("REQ-1", "text", "What").Read();

        Assert.Equal([("text", "What"), ("rationale", "Why")], content.TextsOf(content.Items[0]).Select(text => (text.Field.Name, text.Text)));
    }
}
