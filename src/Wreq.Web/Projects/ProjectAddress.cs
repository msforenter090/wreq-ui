using System.Globalization;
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

    /// <summary>The versions of one item. It leads back to the view before too.</summary>
    History,

    /// <summary>The suspect links, and what has changed at the end of one of them.</summary>
    Review,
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

    /// <summary>In the history: the version that another one is compared with. Without it, the one before.</summary>
    public int? FromVersion { get; init; }

    /// <summary>In the history: the version that is compared. Without it, the newest one.</summary>
    public int? ToVersion { get; init; }

    /// <summary>In the history: the version that is read in full, instead of comparing two.</summary>
    public int? Version { get; init; }

    /// <summary>In the review: the id of the link that is open. Without it, one that belongs to the selected item, or the first one.</summary>
    public string? Link { get; init; }

    public Guid? LinkId => Guid.TryParse(Link, out var id) ? id : null;

    /// <summary>The view is about the selected item only, and was opened from another one.</summary>
    public bool IsAboutOneItem => View is ProjectView.Read or ProjectView.History;

    /// <summary>Reads the part of the address that names the view. Null when there is no such view.</summary>
    public static ProjectView? ReadView(string? part) => part?.ToLowerInvariant() switch
    {
        null => ProjectView.Map,
        "items" => ProjectView.Items,
        "3d" => ProjectView.Graph,
        "read" => ProjectView.Read,
        "history" => ProjectView.History,
        "review" => ProjectView.Review,
        _ => null,
    };

    /// <summary>Reads the number of a version. Null when it is none.</summary>
    public static int? ReadVersion(string? text) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var version) && version > 0 ? version : null;

    public ProjectAddress To(Api.Item item) => To(item.Id);

    /// <summary>The same view with another item, which has versions of its own.</summary>
    public ProjectAddress To(Guid item) => this with { Item = item.ToString(), FromVersion = null, ToVersion = null, Version = null };

    /// <summary>The review of a link, with the item beside that may not fit any more.</summary>
    public ProjectAddress ToReviewOf(Api.Link link) => To(link.From.Id) with { View = ProjectView.Review, Link = link.Id.ToString() };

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
            ProjectView.History => "/history",
            ProjectView.Review => "/review",
            var other => throw new InvalidOperationException($"Unknown view: {other}"),
        };
        (string Name, string? Value)[] parts =
        [
            ("path", Path), ("type", Type), ("unlinked", Unlinked ? "true" : null), ("q", Search), ("item", Item),
            ("from", VersionText(FromVersion)), ("to", VersionText(ToVersion)), ("version", VersionText(Version)),
            ("link", View == ProjectView.Review ? Link : null),
        ];
        var query = string.Join('&', from part in parts where !string.IsNullOrEmpty(part.Value) select $"{part.Name}={Escape(part.Value)}");
        return $"/projects/{Uri.EscapeDataString(Key)}{view}{(query.Length > 0 ? "?" : null)}{query}";
    }

    // No other view has versions.
    private string? VersionText(int? version) => View == ProjectView.History ? version?.ToString(CultureInfo.InvariantCulture) : null;

    // A path is easier to read with its slashes, and they mean nothing in this part of an address.
    private static string Escape(string value) => Uri.EscapeDataString(value).Replace("%2F", "/", StringComparison.Ordinal);
}
