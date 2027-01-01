using System.Diagnostics;
using Wreq.Web.History;

namespace Wreq.Web.Tests.History;

// Removed words are in [ ], added ones in { }, and folded lines are counted.
public sealed class TextDiffTests
{
    [Theory]
    [InlineData("Paid within 30 days.", "Paid within 14 days.", "Paid within [30]{14} days.")]
    [InlineData("An order can be paid.", "An order can be paid later.", "An order can be paid{ later}.")]
    [InlineData("An open order can be paid.", "An order can be paid.", "An[ open] order can be paid.")]
    [InlineData("order is paid", "the order is paid", "{the }order is paid")]
    [InlineData("The user pays with a card, or by invoice.", "The user pays in cash, or by invoice.", "The user pays [with a card]{in cash}, or by invoice.")]
    [InlineData("Refused values explained at the field", "Refused values are explained", "Refused values{ are} explained[ at the field]")]
    [InlineData("Größe", "Grösse", "[Größe]{Grösse}")]
    [InlineData("Nice 🎉 work here", "Nice 🎊 work here", "Nice [🎉]{🎊} work here")]
    [InlineData("", "All of it", "{All of it}")]
    [InlineData("All of it", "", "[All of it]")]
    public void Words_are_marked_within_the_text(string before, string after, string both) => Assert.Equal(both, Show(before, after));

    // They would have "the" and "is" in common, and nobody could read either of them.
    [Fact]
    public void A_sentence_in_the_place_of_another_one_is_shown_apart() => Assert.Equal(
        "[The order is stored when the user confirms it.\n]{The shop sends an invoice, which is the last step.\n}",
        Show("The order is stored when the user confirms it.\n", "The shop sends an invoice, which is the last step.\n"));

    [Fact]
    public void A_change_in_a_table_or_a_heading_is_found() => Assert.Equal(
        "#{#} Limits\n\n| Least | [10]{20} |\n|---|---|",
        Show("# Limits\n\n| Least | 10 |\n|---|---|", "## Limits\n\n| Least | 20 |\n|---|---|"));

    [Fact]
    public void Lines_that_are_not_near_a_change_are_folded()
    {
        var before = Lines(1, 30);

        Assert.Equal(
            $"<1-6>\n{Lines(7, 9)}line [10]{{ten}}\n{Lines(11, 13)}<14-21>\n{Lines(22, 24)}[line 25\n]{Lines(26, 28)}<29-30>\n",
            Show(before, before.Replace("line 10\n", "line ten\n").Replace("line 25\n", "")));
    }

    [Fact]
    public void A_single_line_is_not_folded()
    {
        Assert.Equal($"{Lines(1, 4)}[line 5\n]{Lines(6, 9)}", Show(Lines(1, 9), Lines(1, 9).Replace("line 5\n", "")));
        Assert.Equal($"<1-2>\n{Lines(3, 5)}[line 6\n]{Lines(7, 9)}<10-11>\n", Show(Lines(1, 11), Lines(1, 11).Replace("line 6\n", "")));
        Assert.Equal($"[line 1\n]{Lines(2, 5)}", Show(Lines(1, 5), Lines(2, 5)));
    }

    [Fact]
    public void A_line_break_can_be_all_that_is_different()
    {
        Assert.Equal("One.[ ]{\n\n}Two.", Show("One. Two.", "One.\n\nTwo."));
        Assert.Equal("One.\n{\n}Two.", Show("One.\nTwo.", "One.\n\nTwo."));
        Assert.Equal("one[ ]{\n}two[\n]{ }three", Show("one two\nthree", "one\ntwo three"));
    }

    // What is not removed is the new text, and what is not added is the old one.
    [Fact]
    public void Both_texts_can_be_read_from_the_result()
    {
        var random = new Random(3);
        string[] parts = ["the ", "order", " is", " paid", ", ", "\n", "\n\n", "- ", "|", "🎉", "ß", "   ", "# "];
        for (var i = 0; i < 1000; i++)
        {
            var (before, after) = (Any(), Any());
            var pieces = TextDiff.Of(before, after).SelectMany(block => block.Pieces).ToList();

            Assert.Equal(before, string.Concat(pieces.Where(piece => piece.Kind != PieceKind.Added).Select(piece => piece.Text)));
            Assert.Equal(after, string.Concat(pieces.Where(piece => piece.Kind != PieceKind.Removed).Select(piece => piece.Text)));
            Assert.All(pieces, piece => Assert.NotEmpty(piece.Text));
        }

        string Any() => string.Concat(Enumerable.Range(0, random.Next(40)).Select(_ => parts[random.Next(parts.Length)]));
    }

    // REQ-26: a text can have 900 KB. The two have nothing in common, which takes the longest.
    [Theory]
    [InlineData("\n")]
    [InlineData(" ")]
    public void The_longest_texts_do_not_stop_the_page(string between)
    {
        var before = string.Join(between, Enumerable.Range(0, 130_000).Select(number => $"a{number % 1000}"));
        var after = string.Join(between, Enumerable.Range(0, 130_000).Select(number => $"b{number % 1000}"));
        var clock = Stopwatch.StartNew();

        TextDiff.Of(before, after);

        Assert.InRange(clock.Elapsed.TotalSeconds, 0, 5);
    }

    // A long text can be a single line.
    [Fact]
    public void A_long_line_with_few_changes_is_compared_fast()
    {
        var before = string.Join(' ', Enumerable.Range(0, 150_000).Select(number => $"a{number}"));
        var clock = Stopwatch.StartNew();

        var pieces = Assert.Single(TextDiff.Of(before, before.Replace("a5 ", "b5 ").Replace("a149990 ", ""))).Pieces;

        Assert.Equal(["a5", "b5", " a149990"], pieces.Where(piece => piece.Kind != PieceKind.Same).Select(piece => piece.Text));
        Assert.InRange(clock.Elapsed.TotalSeconds, 0, 5);
    }

    private static string Lines(int from, int to) => string.Concat(Enumerable.Range(from, to - from + 1).Select(number => $"line {number}\n"));

    private static string Show(string before, string after) => string.Concat(TextDiff.Of(before, after).Select(block =>
    {
        var text = string.Concat(block.Pieces.Select(piece => piece.Kind switch
        {
            PieceKind.Removed => $"[{piece.Text}]",
            PieceKind.Added => $"{{{piece.Text}}}",
            _ => piece.Text,
        }));
        var lines = text.TrimEnd('\n').Split('\n');
        Assert.True(block.Folded == 0 || block.Folded == lines.Length);
        return block.Folded == 0 ? text : $"<{lines[0].Split(' ')[1]}-{lines[^1].Split(' ')[1]}>\n";
    }));
}
