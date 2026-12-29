using System.Text.RegularExpressions;
using DiffPlex;

namespace Wreq.Web.Comparing;

public enum Change
{
    None,
    Removed,
    Added,
}

/// <summary>A run of characters within a line that has the same history.</summary>
public sealed record Piece(string Text, Change Change = Change.None);

/// <summary>A line of the old text, the new text, or both.</summary>
/// <param name="Pieces">One for a line that is unchanged, removed or added as a whole; several when only some words differ.</param>
public sealed record DiffLine(params IReadOnlyList<Piece> Pieces)
{
    /// <summary>What happened to the whole line, or null when only some of its words differ.</summary>
    public Change? Whole => Pieces.Count == 1 ? Pieces[0].Change : null;
}

/// <summary>Lines that follow each other.</summary>
/// <param name="Folded">They are unchanged and not near a change, so they can be hidden at first.</param>
public sealed record DiffPart(bool Folded, IReadOnlyList<DiffLine> Lines);

/// <summary>
/// Compares two texts and merges them into one, in which removed and added words are marked. The lines are compared first. A
/// paragraph of Markdown is often one long line, so a line that was changed and not replaced is then compared word by word.
/// </summary>
public static partial class TextDiff
{
    private const int LinesAroundChange = 2; // in Markdown an empty line and the paragraph next to it
    private const int FewestFolded = 3;

    // Below this share of common words, marking single words is harder to read than the old line followed by the new one.
    private const double Similar = 0.5;

    // Comparing every removed line with every added one, or two huge lines by word, takes too long in a text that was replaced.
    private const int MostPairs = 10_000;
    private const int LongestLine = 20_000;

    /// <summary>The merged text in parts, with what is unchanged and further away from a change folded.</summary>
    public static IReadOnlyList<DiffPart> Compare(string? before, string? after)
    {
        var lines = Merge(before, after);
        var near = new bool[lines.Count];
        for (var i = 0; i < lines.Count; i++)
        {
            if (lines[i].Whole != Change.None)
            {
                Array.Fill(near, true, Math.Max(0, i - LinesAroundChange), Math.Min(lines.Count, i + LinesAroundChange + 1) - Math.Max(0, i - LinesAroundChange));
            }
        }

        var parts = new List<DiffPart>();
        for (int start = 0, end; start < lines.Count; start = end)
        {
            for (end = start + 1; end < lines.Count && near[end] == near[start]; end++)
            {
            }

            var folded = !near[start] && end - start >= FewestFolded;
            var part = lines[start..end];
            if (parts.LastOrDefault() is { Folded: false } last && !folded)
            {
                parts[^1] = new DiffPart(false, [.. last.Lines, .. part]);
            }
            else
            {
                parts.Add(new DiffPart(folded, part));
            }
        }

        return parts;
    }

    /// <summary>True when the texts have the same lines. How the lines end does not count.</summary>
    public static bool AreSame(string? before, string? after) => Lines(before).SequenceEqual(Lines(after), StringComparer.Ordinal);

    private static List<DiffLine> Merge(string? before, string? after)
    {
        var diff = Differ.Instance.CreateDiffs(before ?? "", after ?? "", ignoreWhiteSpace: false, ignoreCase: false, new Chunker(Lines));
        var (old, @new) = (diff.PiecesOld, diff.PiecesNew);
        var result = new List<DiffLine>();
        var at = 0;
        foreach (var block in diff.DiffBlocks)
        {
            result.AddRange(old.Skip(at).Take(block.DeleteStartA - at).Select(l => new DiffLine(new Piece(l))));
            AddChanged(result, [.. old.Skip(block.DeleteStartA).Take(block.DeleteCountA)], [.. @new.Skip(block.InsertStartB).Take(block.InsertCountB)]);
            at = block.DeleteStartA + block.DeleteCountA;
        }

        result.AddRange(old.Skip(at).Select(l => new DiffLine(new Piece(l))));
        return result;
    }

    // The lines of one place that differ. Each removed line looks for the added one it was turned into.
    private static void AddChanged(List<DiffLine> result, string[] removed, string[] added)
    {
        var words = removed.Length * (long)added.Length <= MostPairs ? added.Select(CountWords).ToArray() : null;
        var next = 0;
        foreach (var line in removed)
        {
            if (words is null || FindSimilar(line, words, next) is not { } match)
            {
                result.Add(new DiffLine(new Piece(line, Change.Removed)));
                continue;
            }

            for (; next < match; next++)
            {
                result.Add(new DiffLine(new Piece(added[next], Change.Added)));
            }

            result.Add(CompareWords(line, added[next++]));
        }

        result.AddRange(added.Skip(next).Select(l => new DiffLine(new Piece(l, Change.Added))));
    }

    private static int? FindSimilar(string line, Dictionary<string, int>[] added, int from)
    {
        var words = CountWords(line);
        var (best, similarity) = ((int?)null, Similar);
        for (var i = from; i < added.Length; i++)
        {
            var common = words.Sum(w => Math.Min(w.Value, added[i].GetValueOrDefault(w.Key)));
            var share = 2.0 * common / Math.Max(1, words.Values.Sum() + added[i].Values.Sum());
            if (share > similarity || (best is null && share == similarity))
            {
                (best, similarity) = (i, share);
            }
        }

        return best;
    }

    private static Dictionary<string, int> CountWords(string line) => line.Length > LongestLine
        ? []
        : Words(line).Where(w => char.IsLetterOrDigit(w[0])).CountBy(w => w, StringComparer.Ordinal).ToDictionary(StringComparer.Ordinal);

    private static DiffLine CompareWords(string before, string after)
    {
        var diff = Differ.Instance.CreateDiffs(before, after, ignoreWhiteSpace: false, ignoreCase: false, new Chunker(Words));
        var pieces = new List<Piece>();
        var (removed, added) = ("", "");
        var at = 0;
        foreach (var block in diff.DiffBlocks)
        {
            Keep(string.Concat(diff.PiecesOld.Skip(at).Take(block.DeleteStartA - at)));
            removed += string.Concat(diff.PiecesOld.Skip(block.DeleteStartA).Take(block.DeleteCountA));
            added += string.Concat(diff.PiecesNew.Skip(block.InsertStartB).Take(block.InsertCountB));
            at = block.DeleteStartA + block.DeleteCountA;
        }

        Keep(string.Concat(diff.PiecesOld.Skip(at)));
        Flush();
        return new DiffLine(pieces);

        void Keep(string text)
        {
            // Only a space between two changes: "must be" → "should have" reads better than two changed words.
            if (removed.Length + added.Length > 0 && at < diff.PiecesOld.Count && text.Length > 0 && string.IsNullOrWhiteSpace(text))
            {
                removed += text;
                added += text;
            }
            else if (text.Length > 0)
            {
                Flush();
                pieces.Add(new Piece(text));
            }
        }

        void Flush()
        {
            pieces.AddRange(new[] { new Piece(removed, Change.Removed), new Piece(added, Change.Added) }.Where(p => p.Text.Length > 0));
            (removed, added) = ("", "");
        }
    }

    private static string[] Lines(string? text) => string.IsNullOrEmpty(text) ? [] : text.ReplaceLineEndings("\n").Split('\n');

    private static string[] Words(string line) => [.. WordPattern().Matches(line).Select(m => m.Value)];

    [GeneratedRegex(@"\w+|\s+|[^\w\s]")]
    private static partial Regex WordPattern();

    private sealed class Chunker(Func<string, IReadOnlyList<string>> split) : IChunker
    {
        public IReadOnlyList<string> Chunk(string text) => split(text);
    }
}
