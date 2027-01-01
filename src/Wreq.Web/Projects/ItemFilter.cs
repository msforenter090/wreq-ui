using Wreq.Web.Api;

namespace Wreq.Web.Projects;

/// <summary>Finds items in a project that was read. So the result is there while the user is still typing.</summary>
public static class ItemFilter
{
    /// <summary>The items that fit everything the address says (REQ-8). They stay in their order.</summary>
    public static IReadOnlyList<Item> Filter(this ProjectContent content, ProjectAddress address) =>
        [.. content.Search(address.Search).Where(item =>
            (address.Path is null || IsWithin(item.Path, address.Path))
            && (address.Type is null || item.Type == address.Type)
            && (!address.Unlinked || content.MissingAt(item) is not null))];

    /// <summary>
    /// The items that have all these words in their title and texts, in any order (REQ-9). The number of an item is one of
    /// them too. The API finds the same.
    /// </summary>
    public static IReadOnlyList<Item> Search(this ProjectContent content, string? words)
    {
        var all = WordsIn(words);
        return [.. content.Items.Where(item => Array.TrueForAll(all, word => Has(content, item, word)))];
    }

    /// <summary>The items of one type that have all these words. Those with the words in the title come first (REQ-25).</summary>
    public static IEnumerable<Item> Search(this ProjectContent content, string words, string type)
    {
        var all = WordsIn(words);
        return content.Search(words).Where(item => item.Type == type).OrderByDescending(item => Array.TrueForAll(
            all, word => IsNumber(item, word) || item.Title.Contains(word, StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>Whether a path is the other one, or below it.</summary>
    public static bool IsWithin(string path, string above) => path == above || path.StartsWith(above + "/", StringComparison.Ordinal);

    private static string[] WordsIn(string? words) => (words ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    private static bool IsNumber(Item item, string word) => item.Number.Equals(word, StringComparison.OrdinalIgnoreCase);

    private static bool Has(ProjectContent content, Item item, string word) =>
        IsNumber(item, word)
        || content.TextsOf(item).Select(field => field.Text).Append(item.Title).Any(text => text.Contains(word, StringComparison.OrdinalIgnoreCase));
}
