using System.Text.Json;
using Wreq.Web.Api;

namespace Wreq.Web.Comparing;

/// <summary>A field whose value differs between two versions of an item. Null when it had or has no value.</summary>
public sealed record FieldChange(ItemField Field, string? Before, string? After)
{
    /// <summary>The fields that differ, in the order the workflow declares them.</summary>
    public static IReadOnlyList<FieldChange> Between(
        IEnumerable<ItemField> fields, IReadOnlyDictionary<string, JsonElement> before, IReadOnlyDictionary<string, JsonElement> after) =>
        [.. fields.Select(f => new FieldChange(f, Text(before, f), Text(after, f))).Where(c => !TextDiff.AreSame(c.Before, c.After))];

    private static string? Text(IReadOnlyDictionary<string, JsonElement> values, ItemField field) =>
        values.TryGetValue(field.Name, out var value) ? value.ToString() : null;
}
