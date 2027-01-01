using System.Text;
using System.Text.RegularExpressions;

namespace Wreq.Web.History;

public enum PieceKind
{
    Same,
    Removed,
    Added,
}

/// <summary>A part of a text, of which all has stayed, was removed, or was added.</summary>
public sealed record TextPiece(PieceKind Kind, string Text);

/// <summary>Some lines of a text.</summary>
/// <param name="Folded">How many lines are not shown at first, because nothing has changed near them. 0 when all are shown.</param>
public sealed record TextBlock(IReadOnlyList<TextPiece> Pieces, int Folded = 0);

/// <summary>Two versions of a text as one text, as they were written and not as they are formatted (REQ-36).</summary>
public static partial class TextDiff
{
    /// <summary>This many lines before and after a change are shown with it.</summary>
    private const int Near = 3;

    /// <summary>A single line takes no more space than saying that it is not shown.</summary>
    private const int LeastFolded = 2;

    public static IReadOnlyList<TextBlock> Of(string before, string after)
    {
        var (oldLines, newLines) = (LinesOf(before), LinesOf(after));
        var blocks = new List<TextBlock>();
        var pieces = new List<TextPiece>();
        var (done, isAfterChange) = (0, false);
        foreach (var part in Differences.Between(oldLines, newLines))
        {
            AddSame(part.NewStart, isBeforeChange: true);
            pieces.AddRange(WordsOf(string.Concat(oldLines[part.Start..part.End]), string.Concat(newLines[part.NewStart..part.NewEnd])));
            (done, isAfterChange) = (part.NewEnd, true);
        }

        AddSame(newLines.Length, isBeforeChange: false);
        EndBlock();
        return blocks;

        void AddSame(int end, bool isBeforeChange)
        {
            var from = isAfterChange ? Math.Min(done + Near, end) : done;
            var to = isBeforeChange ? Math.Max(end - Near, from) : end;
            if (to - from < LeastFolded)
            {
                AddPiece(done, end);
                return;
            }

            AddPiece(done, from);
            EndBlock();
            blocks.Add(new([new(PieceKind.Same, string.Concat(newLines[from..to]))], to - from));
            AddPiece(to, end);
        }

        void AddPiece(int from, int to)
        {
            if (from < to)
            {
                pieces.Add(new(PieceKind.Same, string.Concat(newLines[from..to])));
            }
        }

        void EndBlock()
        {
            if (pieces.Count > 0)
            {
                blocks.Add(new([.. pieces]));
                pieces.Clear();
            }
        }
    }

    private static List<TextPiece> WordsOf(string before, string after)
    {
        var (oldWords, newWords) = (Split(before), Split(after));
        var parts = Join(Differences.Between([.. oldWords.Select(word => word.Text)], [.. newWords.Select(word => word.Text)]), newWords);

        // Two sentences have some words in common, also when one was written in the place of the other. They can only be read apart.
        var same = CountLetters(newWords) - parts.Sum(part => CountLetters(newWords[part.NewStart..part.NewEnd]));
        if (same * 3 < Math.Min(CountLetters(oldWords), CountLetters(newWords)))
        {
            parts = [new(0, oldWords.Length, 0, newWords.Length)];
        }

        // A text can be very long and have no line break, so its words must not be put together one by one.
        var pieces = new List<TextPiece>();
        var (kind, text) = (PieceKind.Same, new StringBuilder());
        var (oldDone, done) = (0, 0);
        foreach (var part in parts)
        {
            AddSame(part.NewStart);
            var (removed, added) = (TextOf(oldWords[part.Start..part.End]), TextOf(newWords[part.NewStart..part.NewEnd]));

            // When another word is in the place of one, the space before it is still there.
            var space = removed.StartsWith(' ') && added.StartsWith(' ') ? 1 : 0;
            Add(PieceKind.Same, added[..space]);
            Add(PieceKind.Removed, removed[space..]);
            Add(PieceKind.Added, added[space..]);
            (oldDone, done) = (part.End, part.NewEnd);
        }

        AddSame(newWords.Length);
        End();
        return pieces;

        void AddSame(int end)
        {
            for (; done < end; done++, oldDone++)
            {
                var (oldSpace, newSpace) = (oldWords[oldDone].Space, newWords[done].Space);
                Add(PieceKind.Removed, oldSpace == newSpace ? "" : oldSpace);
                Add(oldSpace == newSpace ? PieceKind.Same : PieceKind.Added, newSpace);
                Add(PieceKind.Same, newWords[done].Text);
            }
        }

        void Add(PieceKind next, string more)
        {
            if (more.Length > 0 && next != kind)
            {
                End();
                kind = next;
            }

            text.Append(more);
        }

        void End()
        {
            if (text.Length > 0)
            {
                pieces.Add(new(kind, text.ToString()));
                text.Clear();
            }
        }
    }

    /// <summary>When only a comma has stayed between two changes of a line, they are read as one.</summary>
    private static List<Difference> Join(IReadOnlyList<Difference> parts, Word[] newWords)
    {
        var joined = new List<Difference>();
        foreach (var part in parts)
        {
            if (joined.Count > 0 && !newWords[joined[^1].NewEnd..part.NewStart].Any(word => word.Space.Contains('\n') || word.Text.Any(char.IsLetterOrDigit)))
            {
                joined[^1] = joined[^1] with { End = part.End, NewEnd = part.NewEnd };
            }
            else
            {
                joined.Add(part);
            }
        }

        return joined;
    }

    private static int CountLetters(Word[] words) => words.Sum(word => word.Text.Count(char.IsLetterOrDigit));

    private static string TextOf(Word[] words) => string.Concat(words.Select(word => word.Space + word.Text));

    private static string[] LinesOf(string text) => [.. Line().Matches(text).Select(line => line.Value)];

    private static Word[] Split(string text) =>
        [.. WordWithSpace().Matches(text).Where(word => word.Length > 0).Select(word => new Word(word.Groups["space"].Value, word.Groups["text"].Value))];

    /// <summary>
    /// A word, or a character such as a comma, and the spaces and line breaks before it. Only the words are compared. So a text
    /// that was wrapped in another way is still the same one, and spaces are not what two sentences have in common.
    /// </summary>
    private readonly record struct Word(string Space, string Text);

    // With the end of the line, except for the last one.
    [GeneratedRegex(@"[^\n]*\n|[^\n]+")]
    private static partial Regex Line();

    // A character such as an emoji has two parts, which must stay together. At the end, there can be a space without a word.
    [GeneratedRegex(@"(?<space>\s*)(?<text>[\p{L}\p{M}\p{N}_]+|[\uD800-\uDBFF][\uDC00-\uDFFF]|\S|\z)")]
    private static partial Regex WordWithSpace();
}
