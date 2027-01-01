using Wreq.Web.Api;

namespace Wreq.Web.Projects;

/// <summary>What there is to review (REQ-35).</summary>
/// <param name="Links">The suspect links. While somebody searches, only those of the items that were found.</param>
/// <param name="Open">The link that is shown. It can also be one that is not suspect any more, when the address names it.</param>
public sealed record ReviewList(IReadOnlyList<Link> Links, Link? Open)
{
    /// <param name="found">Null when nobody searches.</param>
    public static ReviewList Of(ProjectContent content, ProjectAddress address, IReadOnlyList<Item>? found)
    {
        var ids = found?.Select(item => item.Id).ToHashSet();
        var links = content.SuspectLinks.Where(link => ids is null || ids.Contains(link.From.Id) || ids.Contains(link.To.Id)).ToList();
        return new(links, address.Link is null
            ? links.Find(link => link.From.Id == address.ItemId) ?? links.Find(link => link.To.Id == address.ItemId) ?? links.FirstOrDefault()
            : content.Links.FirstOrDefault(link => link.Id == address.LinkId));
    }

    /// <summary>
    /// The one to go on with after a link of this list was confirmed: the next one that is still to review, and after the last
    /// one the first. So all links of an item come before those of the next item. Null when there is none.
    /// </summary>
    public Link? After(Link confirmed, ReviewList now)
    {
        // It is not in this list when the address names it, and somebody searches for something else.
        var place = Links.Index().Where(link => link.Item.Id == confirmed.Id).Select(link => link.Index).DefaultIfEmpty(-1).First();
        var left = now.Links.Where(link => link.Id != confirmed.Id).ToList();
        return Links.Skip(place + 1).Concat(Links.Take(place))
            .Select(next => left.Find(link => link.Id == next.Id))
            .FirstOrDefault(link => link is not null) ?? left.FirstOrDefault();
    }
}
