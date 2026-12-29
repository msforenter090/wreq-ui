using Wreq.Web.Api;

namespace Wreq.Web;

/// <summary>
/// The headings above an item's links in the details panel. A workflow only names a link in one direction, so these are the
/// link type's own words ("Verifies", "Verifies this"), except for names with clearer words of their own.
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
}
