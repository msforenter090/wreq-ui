using Wreq.Web.Map;

namespace Wreq.Web.Tests.Map;

public sealed class TypeDiagramTests
{
    // AC-3
    [Fact]
    public void Linked_types_are_in_columns_and_the_others_apart()
    {
        var diagram = TypeDiagram.Of(new SmallProject().With("~", "REQ-1", "REQ-2", "AC-1", "ADR-1").Map());

        Assert.Equal(
            [("requirement", 2, "derived from each other", 0, 0), ("acceptanceCriterion", 1, "", 328, 0), ("screen", 0, "", 328, 72), ("behavioralTest", 0, "", 656, 0)],
            diagram.Boxes.Select(box => (box.Type.Name, box.Count, box.Within, box.X, box.Y)));
        Assert.Equal(("decision", 1), diagram.Apart.Select(apart => (apart.Type.Name, apart.Count)).Single());
        Assert.Equal((58, 130), (diagram.BoxHeight, diagram.Height));
    }

    [Fact]
    public void The_arrows_point_at_what_is_linked_to()
    {
        var arrows = TypeDiagram.Of(new SmallProject().Map()).Arrows.ToDictionary(arrow => arrow.Type.Name);

        Assert.Equal(["verifies", "tests", "implements"], arrows.Keys);
        Assert.Equal("M328 25 H239", arrows["verifies"].Line);
        Assert.Equal("M656 25 H567", arrows["tests"].Line);

        // From the second row up to a place of its own, with the name below the line.
        Assert.Equal("M328 97 H249 V41 H239", arrows["implements"].Line);
        Assert.Equal((318, 114), (arrows["implements"].LabelX, arrows["implements"].LabelY));
        Assert.All(arrows.Values, arrow => Assert.False(arrow.PointsRight));
    }

    [Fact]
    public void A_line_that_passes_a_column_runs_below_the_boxes()
    {
        var workflow = SmallProject.WorkflowOf(
            [SmallProject.Type("a", "A"), SmallProject.Type("b", "B"), SmallProject.Type("c", "C")],
            [new("toA", "c", "a", SuspectOnChange: true, Required: false), new("toB", "c", "b", SuspectOnChange: true, Required: false), new("bToA", "b", "a", SuspectOnChange: true, Required: false)]);

        var diagram = TypeDiagram.Of(new SmallProject(workflow).Map());

        Assert.Equal((58, 78), (diagram.BoxHeight, diagram.Height));
        var below = diagram.Arrows.Single(arrow => arrow.Type.Name == "toA");
        Assert.Equal("M656 41 H644 V76 H249 V41 H239", below.Line);
        Assert.Equal((636, 69), (below.LabelX, below.LabelY));
    }

    [Fact]
    public void A_box_has_space_for_all_its_lines()
    {
        var workflow = SmallProject.WorkflowOf(
            [SmallProject.Type("a", "A"), SmallProject.Type("b", "B")],
            [new("one", "b", "a", SuspectOnChange: true, Required: false), new("two", "b", "a", SuspectOnChange: true, Required: false), new("three", "b", "a", SuspectOnChange: true, Required: false), new("four", "b", "a", SuspectOnChange: true, Required: false)]);

        var diagram = TypeDiagram.Of(new SmallProject(workflow).Map());

        Assert.Equal([25, 41, 57, 73], diagram.Arrows.Select(arrow => int.Parse(arrow.Line.Split(' ')[1])));
        Assert.Equal(90, diagram.BoxHeight);
    }

    [Fact]
    public void In_a_circle_one_arrow_points_right()
    {
        var workflow = SmallProject.WorkflowOf(
            [SmallProject.Type("a", "A"), SmallProject.Type("b", "B")], [new("toB", "a", "b", SuspectOnChange: true, Required: false), new("toA", "b", "a", SuspectOnChange: true, Required: false)]);

        var arrows = TypeDiagram.Of(new SmallProject(workflow).Map()).Arrows;

        Assert.Equal([("toB", true, "M325 25 H236"), ("toA", false, "M328 41 H239")], arrows.Select(arrow => (arrow.Type.Name, arrow.PointsRight, arrow.Line)));
    }

    [Fact]
    public void A_type_with_links_only_to_itself_has_a_box_without_an_arrow()
    {
        var diagram = TypeDiagram.Of(new SmallProject(SmallProject.WorkflowOf([SmallProject.Type("note", "N")], [new("repeats", "note", "note", SuspectOnChange: true, Required: false)])).Map());

        Assert.Equal("repeats each other", Assert.Single(diagram.Boxes).Within);
        Assert.Empty(diagram.Arrows);
        Assert.Empty(diagram.Apart);
    }

    [Fact]
    public void Without_links_every_type_is_apart()
    {
        var diagram = TypeDiagram.Of(new SmallProject(SmallProject.WorkflowOf([SmallProject.Type("note", "N")], [])).Map());

        Assert.Empty(diagram.Boxes);
        Assert.Single(diagram.Apart);
    }
}
