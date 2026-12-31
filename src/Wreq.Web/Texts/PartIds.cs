using System.Text.RegularExpressions;

namespace Wreq.Web.Texts;

/// <summary>Gives each heading of a page an id of its own.</summary>
public sealed partial class PartIds
{
    // Without it, a heading could get the id of something else in the page.
    private const string Prefix = "part-";

    private readonly HashSet<string> _used = [];

    /// <summary>"Known weak spots" becomes <c>part-known-weak-spots</c>, and the second one <c>part-known-weak-spots-2</c>.</summary>
    public string Next(string words)
    {
        var name = Prefix + NoLetters().Replace(words.ToLowerInvariant(), "-").Trim('-');
        var id = name;
        for (var number = 2; !_used.Add(id); number++)
        {
            id = $"{name}-{number}";
        }

        return id;
    }

    [GeneratedRegex(@"[^\p{L}\p{N}]+")]
    private static partial Regex NoLetters();
}
