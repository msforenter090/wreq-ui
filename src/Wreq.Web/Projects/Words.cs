using System.Text.RegularExpressions;

namespace Wreq.Web.Projects;

/// <summary>The names in a workflow, as words for people (REQ-28).</summary>
public static partial class Words
{
    /// <summary><c>acceptanceCriterion</c> becomes "Acceptance criterion", and <c>usedInUI</c> "Used in UI".</summary>
    public static string Of(string name)
    {
        var text = Within(name);
        return char.ToUpperInvariant(text[0]) + text[1..];
    }

    /// <summary>The same words within a sentence: "acceptance criterion".</summary>
    public static string Within(string name) => string.Join(
        ' ', NextWord().Split(name).Select(word => word.Length > 1 && word.All(char.IsUpper) ? word : word.ToLowerInvariant()));

    /// <summary>What a link says about the item it starts at. <c>derivesFrom</c> has words of its own.</summary>
    public static string OfLink(string type) => type == "derivesFrom" ? "Derived from" : Of(type);

    [GeneratedRegex("(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])")]
    private static partial Regex NextWord();
}
