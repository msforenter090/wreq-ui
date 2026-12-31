using Wreq.Web.Api;

namespace Wreq.Web.Projects;

public static class Columns
{
    /// <summary>
    /// The column of each item type: the longest way from it to a type that links to nothing. Links within a type do not
    /// count.
    /// </summary>
    public static Dictionary<string, int> Of(Workflow workflow)
    {
        var order = workflow.ItemTypes.Index().ToDictionary(type => type.Item.Name, type => type.Index);

        // Link types can form a circle, and then one of them must not count. The columns should follow the links that are
        // required, and the first type in the workflow should stay on the left.
        var links = workflow.LinkTypes.Where(link => link.From != link.To)
            .OrderByDescending(link => link.Required).ThenByDescending(link => order[link.To] < order[link.From]);
        var counted = new List<LinkType>();
        foreach (var link in links)
        {
            if (!IsWay(link.To, link.From))
            {
                counted.Add(link);
            }
        }

        return workflow.ItemTypes.ToDictionary(type => type.Name, type => ColumnOf(type.Name));

        bool IsWay(string from, string to) => counted.Any(link => link.From == from && (link.To == to || IsWay(link.To, to)));

        int ColumnOf(string type) => counted.Where(link => link.From == type).Select(link => ColumnOf(link.To) + 1).DefaultIfEmpty().Max();
    }
}
