using Wreq.Web.Api;

namespace Wreq.Web.History;

/// <summary>A field with another value.</summary>
/// <param name="Before">Null when it had no value.</param>
/// <param name="Text">Both values as one text. Null for a choice or a number, which are short enough to be shown in full.</param>
public sealed record FieldChange(string Field, string? Before, string? After, IReadOnlyList<TextBlock>? Text);

/// <summary>What is different between two versions of an item.</summary>
/// <param name="Changed">In the order of the workflow.</param>
/// <param name="Same">The other fields that have a value.</param>
public sealed record Comparison(int From, int To, IReadOnlyList<FieldChange> Changed, IReadOnlyList<string> Same)
{
    public static Comparison Of(ItemType type, VersionContent from, VersionContent to)
    {
        var changed = new List<FieldChange>();
        var same = new List<string>();
        foreach (var field in type.Fields)
        {
            var (before, after) = (ValueOf(from, field), ValueOf(to, field));
            if (before != after)
            {
                changed.Add(new(field.Name, before, after, field.IsList || field.IsWholeNumber ? null : TextDiff.Of(before ?? "", after ?? "")));
            }
            else if (after is not null)
            {
                same.Add(field.Name);
            }
        }

        return new(from.Version, to.Version, changed, same);
    }

    // How a line ends cannot be seen, and depends on the program that has sent the text.
    private static string? ValueOf(VersionContent version, Field field) =>
        version.Fields.TextOf(field.Name)?.Replace("\r\n", "\n", StringComparison.Ordinal);
}
