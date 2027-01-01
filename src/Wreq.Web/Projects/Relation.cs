using Wreq.Web.Api;

namespace Wreq.Web.Projects;

/// <summary>A way in which an item can be linked with another one: a type of link, and the end that the item is at.</summary>
/// <param name="IsFrom">The item is the one that depends on the other.</param>
public sealed record Relation(LinkType Link, bool IsFrom)
{
    public string OtherType => IsFrom ? Link.To : Link.From;

    /// <summary>What the links are under in the details of the item: "Derived from", or "Derived from this" at the other end.</summary>
    public string Name => IsFrom ? Words.OfLink(Link.Name) : $"{Words.OfLink(Link.Name)} this";

    /// <summary>First those in which the item depends on others, and then those in which others depend on it.</summary>
    public static IEnumerable<Relation> Of(Workflow workflow, string itemType) =>
        from isFrom in new[] { true, false }
        from link in workflow.LinkTypes
        where (isFrom ? link.From : link.To) == itemType
        select new Relation(link, isFrom);

    /// <summary>
    /// A new item that starts such a link, such as "derived requirement" (REQ-24). The link is only named when the types do not
    /// say which one it is.
    /// </summary>
    public static string NameOfNew(LinkType link, Workflow workflow)
    {
        var item = Words.Within(link.From);
        if (link.Name == Words.Derives)
        {
            return $"derived {item}";
        }

        var isClear = link.From != link.To && workflow.LinkTypes.Count(other => (other.From, other.To) == (link.From, link.To)) == 1;
        return isClear ? item : $"{item} ({Words.Within(link.Name)})";
    }
}
