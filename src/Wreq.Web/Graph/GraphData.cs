using System.Text.Json.Serialization;
using Wreq.Web.Api;
using Wreq.Web.Projects;

namespace Wreq.Web.Graph;

/// <summary>A dot of the 3D view: the project, a path or an item.</summary>
/// <param name="Id">The id of an item, or the path. The project has none of its own.</param>
/// <param name="Color">Dots with the same number have the same color. Null for the project.</param>
/// <param name="Size">How much room the dot takes.</param>
public sealed record GraphDot(string Id, string Name, DotKind Kind, int? Color, int Size);

/// <param name="From">The dot that is further away from the middle.</param>
public sealed record GraphLine(string From, string To, LineKind Kind, bool IsSuspect);

[JsonConverter(typeof(JsonStringEnumConverter<DotKind>))]
public enum DotKind
{
    Project,
    Path,
    Item,
}

[JsonConverter(typeof(JsonStringEnumConverter<LineKind>))]
public enum LineKind
{
    /// <summary>Holds the tree together, and is no link of the project.</summary>
    Branch,

    /// <summary>The link that places an item under another one.</summary>
    Tree,

    /// <summary>Every other link.</summary>
    Cross,
}

/// <summary>What there is to draw in the 3D view (REQ-12): a project as a tree, with some additional lines.</summary>
public sealed class GraphData
{
    /// <summary>With more paths than this, their colors repeat.</summary>
    public const int Colors = 7;

    private const string Middle = "";
    private const int ProjectSize = 40;
    private const int PathSize = 16;
    private const int StartSize = 6;

    private readonly ProjectContent _content;

    public IReadOnlyList<GraphDot> Dots { get; }

    public IReadOnlyList<GraphLine> Lines { get; }

    public GraphData(ProjectContent content)
    {
        _content = content;
        var tree = TreeOf(content);
        var starts = Columns.Of(content.Workflow).Where(type => type.Value == 0).Select(type => type.Key).ToHashSet();
        var colors = content.Items.Select(item => item.Path).Distinct().Order(StringComparer.Ordinal).Index()
            .ToDictionary(path => path.Item, path => path.Index % Colors);
        var paths = content.Items.Where(item => !tree.ContainsKey(item.Id)).Select(item => item.Path).Distinct().Order(StringComparer.Ordinal).ToList();

        Dots =
        [
            new GraphDot(Middle, content.Project.Name, DotKind.Project, null, ProjectSize),
            .. paths.Select(path => new GraphDot(path, path, DotKind.Path, colors[path], PathSize)),
            .. content.Items.Select(item => new GraphDot(
                item.Id.ToString(), $"{item.Number} {item.Title}", DotKind.Item, colors[item.Path],
                (starts.Contains(item.Type) ? StartSize : 1) + CountDependents(item))),
        ];
        Lines =
        [
            .. paths.Select(path => new GraphLine(path, Middle, LineKind.Branch, false)),
            .. content.Items.Where(item => !tree.ContainsKey(item.Id))
                .Select(item => new GraphLine(item.Id.ToString(), item.Path, LineKind.Branch, false)),
            .. content.Links.Select(link => new GraphLine(
                link.From.Id.ToString(), link.To.Id.ToString(), tree.GetValueOrDefault(link.From.Id) == link ? LineKind.Tree : LineKind.Cross, link.Suspect)),
        ];
    }

    /// <summary>Whether the other one looks the same, although it was read at another time.</summary>
    public bool IsLike(GraphData other) => Dots.SequenceEqual(other.Dots) && Lines.SequenceEqual(other.Lines);

    /// <summary>
    /// The items that stay bright, when others are dimmed: those that were found (REQ-9), or else the selected item with
    /// those it is linked with. Null when nothing is dimmed.
    /// </summary>
    public IReadOnlyList<Guid>? Bright(Item? selected, IReadOnlyList<Item>? found)
    {
        if (found is not null)
        {
            // The selected one can still be seen among them.
            return [.. found.Select(item => item.Id).Union(selected is null ? [] : [selected.Id])];
        }

        return selected is null
            ? null
            : [.. _content.LinksFrom(selected).Select(link => link.To.Id).Concat(_content.LinksTo(selected).Select(link => link.From.Id)).Prepend(selected.Id).Distinct()];
    }

    /// <summary>An item has only one place, so its first link decides. Links can form a circle, and one of them then has to be a line only.</summary>
    private static Dictionary<Guid, Link> TreeOf(ProjectContent content)
    {
        var tree = new Dictionary<Guid, Link>();
        foreach (var item in content.Items)
        {
            if (content.LinksFrom(item).FirstOrDefault(link => !IsUnder(link.To.Id, item.Id)) is { } first)
            {
                tree.Add(item.Id, first);
            }
        }

        return tree;

        bool IsUnder(Guid at, Guid other)
        {
            while (at != other)
            {
                if (!tree.TryGetValue(at, out var link))
                {
                    return false;
                }

                at = link.To.Id;
            }

            return true;
        }
    }

    /// <summary>All items that link to this one, directly or through others.</summary>
    private int CountDependents(Item item)
    {
        var seen = new HashSet<Guid> { item.Id };
        var next = new Queue<Item>([item]);
        while (next.TryDequeue(out var at))
        {
            foreach (var link in _content.LinksTo(at).Where(link => seen.Add(link.From.Id)))
            {
                next.Enqueue(_content[link.From.Id]);
            }
        }

        return seen.Count - 1;
    }
}
