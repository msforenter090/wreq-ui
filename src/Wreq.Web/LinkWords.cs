using Wreq.Web.Api;

namespace Wreq.Web;

/// <summary>
/// The words for an item's links: the headings in the details panel, and what a closed branch on the map hides. A workflow only
/// names a link in one direction, so these are the link type's own words ("Verifies", "Verifies this"), except for names with
/// clearer words of their own.
/// </summary>
public static class LinkWords
{
    private const string DerivesFrom = "derivesFrom";

    /// <summary>Above the items this item links to.</summary>
    public static string Outgoing(Link link)
    {
        ArgumentNullException.ThrowIfNull(link);
        return link.Type == DerivesFrom ? "Derived from" : ProjectData.Words(link.Type);
    }

    /// <summary>Above the items that link to this item.</summary>
    public static string Incoming(Link link)
    {
        ArgumentNullException.ThrowIfNull(link);
        return link.Type == DerivesFrom
            ? $"Derived {ProjectData.Words(link.From.Type).ToLowerInvariant()}s"
            : $"{ProjectData.Words(link.Type)} this";
    }

    /// <summary>How many items are indented under one on the map, e.g. "3 derived".</summary>
    public static string Below(LinkType link, int count)
    {
        ArgumentNullException.ThrowIfNull(link);
        return link.Name == DerivesFrom ? $"{count} derived" : $"{count} below";
    }
}
