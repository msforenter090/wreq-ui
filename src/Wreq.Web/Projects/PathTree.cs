namespace Wreq.Web.Projects;

/// <summary>A path in the tree of a project (REQ-8).</summary>
/// <param name="Name">Its last part.</param>
/// <param name="Count">The number of items at this path and below it.</param>
public sealed record PathTree(string Path, string Name, int Count, IReadOnlyList<PathTree> Below)
{
    private const string Root = "~";

    /// <summary>Every path that has items, and the paths above them.</summary>
    public static PathTree Of(ProjectContent content)
    {
        return At(Root, [.. content.Items.Select(item => item.Path)]);

        static PathTree At(string path, IReadOnlyCollection<string> within)
        {
            var below = within.Where(item => item != path)
                .GroupBy(item => item.IndexOf('/', path.Length + 1) is var end and >= 0 ? item[..end] : item)
                .OrderBy(next => next.Key, StringComparer.Ordinal)
                .Select(next => At(next.Key, [.. next]));
            return new PathTree(path, path[(path.LastIndexOf('/') + 1)..], within.Count, [.. below]);
        }
    }
}
