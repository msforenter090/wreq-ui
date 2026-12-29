using Wreq.Web.Api;

namespace Wreq.Web;

/// <summary>
/// The words for an item's links: the headings in the details panel, the buttons that add one, and what a closed branch on the
/// map hides. A workflow only names a link in one direction, so these are the link type's own words ("Verifies", "Verifies
/// this"), except for names with clearer words of their own.
/// </summary>
public static class LinkWords
{
    private const string DerivesFrom = "derivesFrom";

    /// <summary>Above the items this item links to.</summary>
    public static string Outgoing(string linkType) => linkType == DerivesFrom ? "Derived from" : ProjectData.Words(linkType);

    /// <summary>Above the items that link to this item.</summary>
    public static string Incoming(Link link)
    {
        ArgumentNullException.ThrowIfNull(link);
        return link.Type == DerivesFrom
            ? $"Derived {ProjectData.Words(link.From.Type).ToLowerInvariant()}s"
            : $"{ProjectData.Words(link.Type)} this";
    }

    /// <summary>The button on an item that creates another one linked to it. Names the link when others go between the same types.</summary>
    public static string AddItem(LinkType link, IEnumerable<LinkType> all)
    {
        ArgumentNullException.ThrowIfNull(link);
        var type = Lower(link.From);
        return link.Name == DerivesFrom ? $"Add derived {type}"
            : link.From == link.To || all.Count(l => l.From == link.From && l.To == link.To) > 1 ? $"Add {type} ({Lower(link.Name)} this)"
            : $"Add {type}";
    }

    /// <summary>The button on an item that links it to an existing one.</summary>
    public static string AddLink(LinkType link)
    {
        ArgumentNullException.ThrowIfNull(link);
        return $"{(link.Name == DerivesFrom ? "Derive from" : ProjectData.Words(link.Name))} another {Lower(link.To)}";
    }

    /// <summary>How many items are indented under one on the map, e.g. "3 derived".</summary>
    public static string Below(LinkType link, int count)
    {
        ArgumentNullException.ThrowIfNull(link);
        return link.Name == DerivesFrom ? $"{count} derived" : $"{count} below";
    }

    private static string Lower(string identifier) => ProjectData.Words(identifier).ToLowerInvariant();
}
