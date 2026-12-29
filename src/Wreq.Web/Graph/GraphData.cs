using Wreq.Web.Api;

namespace Wreq.Web.Graph;

/// <param name="Id">The item's id, the path, or <c>~</c> for the project.</param>
/// <param name="Kind"><c>project</c>, <c>path</c> or <c>item</c>.</param>
/// <param name="Level">The column of the item's type: 0 starts a chain, 1 links to those, and so on.</param>
/// <param name="Branch">The number of the path it hangs under, for its color. -1 for the project.</param>
/// <param name="Weight">How many items depend on it, directly or through others.</param>
public sealed record GraphNode(string Id, string Title, string Kind, int Level, int Branch, int Weight);

/// <param name="From">The end nearer to the middle: what the other end depends on.</param>
/// <param name="Kind"><c>branch</c> holds the tree together and is no link of the project, <c>tree</c> is a link that does, and
/// <c>cross</c> any other link.</param>
public sealed record GraphLink(string From, string To, string Kind, bool Suspect);

/// <summary>
/// A project as a tree with cross links, for the 3D view: the project in the middle, a branch per path, and every item under the
/// one it links to. Only what is drawn is in it; the script places it.
/// </summary>
public sealed record GraphData(IReadOnlyList<GraphNode> Nodes, IReadOnlyList<GraphLink> Links)
{
    public const string ProjectId = "~";

    public static GraphData Create(ProjectData data)
    {
        ArgumentNullException.ThrowIfNull(data);

        var parents = Parents(data);
        var tops = data.Items.ToDictionary(i => i.Id, i => Top(i.Id, parents));
        var paths = tops.Values.Distinct().Select(id => data.Find(id)!.Path).Distinct().Order(StringComparer.Ordinal).ToList();

        var nodes = new List<GraphNode> { new(ProjectId, data.Key, "project", 0, -1, 0) };
        nodes.AddRange(paths.Select((p, n) => new GraphNode(p, ShortName(p, paths), "path", 0, n, 0)));
        nodes.AddRange(data.Items.Select(i => new GraphNode(
            i.Id.ToString(), i.Title, "item", data.Column(i.Type), paths.IndexOf(data.Find(tops[i.Id])!.Path), Dependents(data, i))));

        var links = paths.Select(p => new GraphLink(ProjectId, p, "branch", false)).ToList();
        links.AddRange(data.Items.Where(i => !parents.ContainsKey(i.Id)).Select(i => new GraphLink(i.Path, i.Id.ToString(), "branch", false)));
        links.AddRange(data.Links.Select(l => new GraphLink(
            l.To.Id.ToString(), l.From.Id.ToString(), parents.GetValueOrDefault(l.From.Id) == l ? "tree" : "cross", l.Suspect)));
        return new GraphData(nodes, links);
    }

    /// <summary>The nodes that stay bright: what the search finds, or else the selected item and what it links with. Null for all.</summary>
    public static IReadOnlyList<string>? Lit(ProjectData data, Guid? selected, string? search)
    {
        ArgumentNullException.ThrowIfNull(data);

        if (!string.IsNullOrWhiteSpace(search))
        {
            return [.. data.Items.Where(i => i.Id == selected || ProjectData.Matches(i, search)).Select(i => i.Id.ToString())];
        }

        return data.Find(selected) is not { } item
            ? null
            : [.. data.LinksFrom(item).Select(l => l.To.Id).Concat(data.LinksTo(item).Select(l => l.From.Id)).Prepend(item.Id)
                .Distinct().Select(id => id.ToString())];
    }

    // The link that places an item under another: to an earlier column, or to its source in the same path as on the map.
    private static Dictionary<Guid, Link> Parents(ProjectData data)
    {
        var parents = new Dictionary<Guid, Link>();
        foreach (var item in data.Items)
        {
            var link = data.LinksFrom(item).FirstOrDefault(l => data.Column(l.To.Type) < data.Column(l.From.Type))
                ?? data.NestingLinks(item).FirstOrDefault(l => data.Find(l.To.Id)!.Path == item.Path);
            // Items may derive from each other in a circle; the one that would close it hangs under its path instead.
            if (link is not null && Top(link.To.Id, parents) != item.Id)
            {
                parents.Add(item.Id, link);
            }
        }

        return parents;
    }

    private static Guid Top(Guid id, Dictionary<Guid, Link> parents)
    {
        while (parents.TryGetValue(id, out var link))
        {
            id = link.To.Id;
        }

        return id;
    }

    private static int Dependents(ProjectData data, Item item)
    {
        var seen = new HashSet<Guid> { item.Id };
        var next = new Stack<Item>([item]);
        while (next.TryPop(out var current))
        {
            foreach (var link in data.LinksTo(current).Where(l => seen.Add(l.From.Id)))
            {
                next.Push(data.Find(link.From.Id)!);
            }
        }

        return seen.Count - 1;
    }

    // The last part of the path, with as many parts before it as needed to tell it from the others.
    private static string ShortName(string path, List<string> all)
    {
        var parts = path.Split('/');
        for (var count = 1; count < parts.Length; count++)
        {
            var name = string.Join('/', parts[^count..]);
            if (!all.Exists(p => p != path && p.EndsWith("/" + name, StringComparison.Ordinal)))
            {
                return name;
            }
        }

        return path;
    }
}
