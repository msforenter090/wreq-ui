using Microsoft.AspNetCore.WebUtilities;

namespace Wreq.Web.Projects;

public enum ProjectView
{
    Map,
    Items,

    /// <summary>The project as a tree in space.</summary>
    Graph,

    /// <summary>One item in full width. It is opened from another view, and leads back to that one.</summary>
    Read,
}

/// <summary>
/// The address of a page about a project: the view, what it is limited to, and the selected item. So bookmarks, the back
/// button and reloading work (REQ-29). Its values can come from the address bar, so they can be anything.
/// </summary>
public sealed record ProjectAddress(string Key)
{
    public ProjectView View { get; init; }

    /// <summary>Only items at this path and below it.</summary>
    public string? Path { get; init; }

    /// <summary>Only items of this type.</summary>
    public string? Type { get; init; }

    /// <summary>Only items that nothing links to yet (REQ-10).</summary>
    public bool Unlinked { get; init; }

    /// <summary>Only items that have all these words.</summary>
    public string? Search { get; init; }

    /// <summary>The id of the selected item.</summary>
    public string? Item { get; init; }

    public Guid? ItemId => Guid.TryParse(Item, out var id) ? id : null;

    /// <summary>Reads the part of the address that names the view. Null when there is no such view.</summary>
    public static ProjectView? ReadView(string? part) => part?.ToLowerInvariant() switch
    {
        null => ProjectView.Map,
        "items" => ProjectView.Items,
        "3d" => ProjectView.Graph,
        "read" => ProjectView.Read,
        _ => null,
    };

    public ProjectAddress To(Api.Item item) => this with { Item = item.Id.ToString() };

    /// <summary>Whether an address leads to this project too, and selects the same item or also none.</summary>
    public bool HasSameItem(Uri address)
    {
        var project = new ProjectAddress(Key).ToString();
        return (address.AbsolutePath == project || address.AbsolutePath.StartsWith(project + "/", StringComparison.Ordinal))
            && QueryHelpers.ParseQuery(address.Query).GetValueOrDefault("item").ToString() == (Item ?? "");
    }

    public override string ToString()
    {
        var view = View switch
        {
            ProjectView.Map => "",
            ProjectView.Items => "/items",
            ProjectView.Graph => "/3d",
            ProjectView.Read => "/read",
            var other => throw new InvalidOperationException($"Unknown view: {other}"),
        };
        var query = string.Join(
            '&',
            from part in new[] { ("path", Path), ("type", Type), ("unlinked", Unlinked ? "true" : null), ("q", Search), ("item", Item) }
            where !string.IsNullOrEmpty(part.Item2)
            select $"{part.Item1}={Escape(part.Item2)}");
        return $"/projects/{Uri.EscapeDataString(Key)}{view}{(query.Length > 0 ? "?" : null)}{query}";
    }

    // A path is easier to read with its slashes, and they mean nothing in this part of an address.
    private static string Escape(string value) => Uri.EscapeDataString(value).Replace("%2F", "/", StringComparison.Ordinal);
}
