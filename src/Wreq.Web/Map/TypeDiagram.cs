using Wreq.Web.Api;
using Wreq.Web.Projects;

namespace Wreq.Web.Map;

/// <param name="Within">What its items can be to each other, such as "derived from each other". There is no arrow for that.</param>
public sealed record TypeBox(ItemType Type, int Count, string Within, int X, int Y);

/// <param name="Line">The way of the line, as SVG writes it. It starts at the box on the right.</param>
/// <param name="PointsRight">Only when the link types form a circle. All other arrows point to the left.</param>
public sealed record TypeArrow(LinkType Type, string Line, bool PointsRight, int LabelX, int LabelY);

/// <summary>
/// The upper part of the map: the item types of the workflow above the columns of their items, and the links between them.
/// All numbers are pixels.
/// </summary>
/// <param name="Apart">The types that take part in no link, with their number of items.</param>
public sealed record TypeDiagram(
    IReadOnlyList<TypeBox> Boxes, IReadOnlyList<TypeArrow> Arrows, IReadOnlyList<(ItemType Type, int Count)> Apart, int BoxHeight, int Height)
{
    /// <summary>The width of an item, and the space between two columns of them.</summary>
    public const int ItemWidth = 272;
    public const int Gap = 56;

    /// <summary>Less than an item, so that the names of the links have space between the boxes.</summary>
    public const int BoxWidth = 236;

    private const int ColumnWidth = ItemWidth + Gap;
    private const int BetweenRows = 14;
    private const int FirstPlace = 25;
    private const int BetweenPlaces = 16;
    private const int BetweenTurns = 8;
    private const int LaneHeight = 20;
    private const int Tip = 3;

    public static TypeDiagram Of(ProjectMap map)
    {
        var workflow = map.Content.Workflow;
        var linked = workflow.ItemTypes.Where(type => workflow.LinkTypes.Any(link => type.Name == link.From || type.Name == link.To)).ToList();
        var rows = linked.GroupBy(type => map.ColumnOf(type.Name)).SelectMany(column => column.Index()).ToDictionary(at => at.Item.Name, at => at.Index);
        var ways = WaysOf(map, rows);

        // Each line has its own place at a box, so a type with many of them needs a higher one.
        var lastPlace = Math.Max(1, ways.Select(way => Math.Max(way.LeftPlace, way.RightPlace)).DefaultIfEmpty().Max());
        var boxHeight = (2 * FirstPlace) - 8 + (BetweenPlaces * lastPlace);
        var rowsHeight = ((rows.Values.DefaultIfEmpty().Max() + 1) * (boxHeight + BetweenRows)) - BetweenRows;

        var lanes = ways.Count(way => way.Lane > 0);
        var counts = map.Content.Items.CountBy(item => item.Type).ToDictionary();
        return new TypeDiagram(
            [.. linked.Select(type => new TypeBox(
                type, counts.GetValueOrDefault(type.Name), WithinOf(workflow, type), ColumnWidth * map.ColumnOf(type.Name), YOf(type.Name)))],
            [.. ways.Select(way => Draw(way, YOf(way.Left), YOf(way.Right), rowsHeight, lanes))],
            [.. workflow.ItemTypes.Except(linked).Select(type => (type, counts.GetValueOrDefault(type.Name)))],
            boxHeight,
            rowsHeight + (LaneHeight * lanes));

        int YOf(string type) => rows[type] * (boxHeight + BetweenRows);
    }

    private static string WithinOf(Workflow workflow, ItemType type) => string.Join(
        ", ",
        from link in workflow.LinkTypes
        where link.From == type.Name && link.To == type.Name
        select $"{Words.OfLink(link.Name).ToLowerInvariant()} each other");

    /// <summary>The way of a line between two boxes.</summary>
    /// <param name="LeftPlace">Its place among the lines at the right edge of the box on the left.</param>
    /// <param name="RightPlace">Its place among those at the left edge of the box on the right.</param>
    /// <param name="Turn">Its place among the lines that go up or down beside the box on the left. 0 is next to that box.</param>
    /// <param name="Lane">Lines that pass other columns run below all boxes, the first one in lane 1. 0 for all others.</param>
    private sealed record Way(
        LinkType Type, string Left, string Right, int LeftColumn, int RightColumn, int LeftPlace, int RightPlace, int Turn, int Lane)
    {
        public bool PointsRight => Type.From == Left;
    }

    private static List<Way> WaysOf(ProjectMap map, Dictionary<string, int> rows)
    {
        var lines = (
            from link in map.Content.Workflow.LinkTypes
            where link.From != link.To
            let ends = map.ColumnOf(link.From) < map.ColumnOf(link.To) ? (Left: link.From, Right: link.To) : (Left: link.To, Right: link.From)
            let columns = (Left: map.ColumnOf(ends.Left), Right: map.ColumnOf(ends.Right))
            let isLong = columns.Right - columns.Left > 1
            orderby isLong, rows[ends.Right]
            select (Link: link, ends.Left, ends.Right, Columns: columns, IsLong: isLong)).ToList();

        // The line from the lowest box turns next to the box on the left. So it does not cross those from above.
        return [.. lines.Select((line, index) => new Way(
            line.Link,
            line.Left,
            line.Right,
            line.Columns.Left,
            line.Columns.Right,
            lines.Take(index).Count(other => other.Left == line.Left),
            lines.Take(index).Count(other => other.Right == line.Right),
            lines.Skip(index + 1).Count(other => other.Columns.Left == line.Columns.Left),
            line.IsLong ? lines.Take(index + 1).Count(other => other.IsLong) : 0))];
    }

    private static TypeArrow Draw(Way way, int leftTop, int rightTop, int rowsHeight, int lanes)
    {
        var (leftY, rightY) = (leftTop + FirstPlace + (BetweenPlaces * way.LeftPlace), rightTop + FirstPlace + (BetweenPlaces * way.RightPlace));

        // The tip needs some space before the box that it points at.
        var leftX = (ColumnWidth * way.LeftColumn) + BoxWidth + (way.PointsRight ? 0 : Tip);
        var rightX = (ColumnWidth * way.RightColumn) - (way.PointsRight ? Tip : 0);
        var turn = leftX + 10 + (BetweenTurns * way.Turn);

        if (way.Lane > 0)
        {
            var laneY = rowsHeight + (LaneHeight * way.Lane) - 2;
            var down = rightX - 4 - (BetweenTurns * way.Lane);

            // The names are on the left of all lines that go down to a lane.
            return Arrow($"M{rightX} {rightY} H{down} V{laneY} H{turn} V{leftY} H{leftX}", rightX - 12 - (BetweenTurns * lanes), laneY - 7);
        }

        // The name is above the line, or below it where the line goes up from there.
        return leftY == rightY
            ? Arrow($"M{rightX} {rightY} H{leftX}", rightX - 10, rightY - 7)
            : Arrow($"M{rightX} {rightY} H{turn} V{leftY} H{leftX}", rightX - 10, rightY + (leftY < rightY ? 17 : -7));

        TypeArrow Arrow(string line, int labelX, int labelY) => new(way.Type, line, way.PointsRight, labelX, labelY);
    }
}
