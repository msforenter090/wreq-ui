using Wreq.Web.Comparing;

namespace Wreq.Web.Tests.Comparing;

public class TextDiffTests
{
    [Fact]
    public void Changed_words_are_marked_within_their_line()
    {
        Assert.Equal(["An item [-must-][+should+] have a `title` of [-100-][+200+] characters."],
            Show("An item must have a `title` of 100 characters.", "An item should have a `title` of 200 characters."));
    }

    [Fact]
    public void Words_changed_one_after_the_other_are_one_change()
    {
        Assert.Equal(["The list of items [-is shown-][+gets sorted+] by title and path."],
            Show("The list of items is shown by title and path.", "The list of items gets sorted by title and path."));
    }

    [Fact]
    public void A_line_that_was_replaced_is_not_mixed_with_the_new_one()
    {
        Assert.Equal(["[-Links are kept for history.-]", "[+A project has a key of capital letters.+]"],
            Show("Links are kept for history.", "A project has a key of capital letters."));
    }

    [Fact]
    public void A_changed_line_is_found_behind_a_new_one()
    {
        Assert.Equal(["[+Something else entirely, before it.+]", "The API lists [-all-][+some+] items of a project."],
            Show("The API lists all items of a project.", "Something else entirely, before it.\nThe API lists some items of a project."));
    }

    [Fact]
    public void Lines_can_be_added_and_removed()
    {
        Assert.Equal(["- one", "[--two-]"], Show("- one\n-two", "- one"));
        Assert.Equal(["- one", "[+- two+]"], Show("- one", "- one\n- two"));
        Assert.Equal(["[+New+]"], Show(null, "New")); // and not an empty line that was removed
        Assert.Equal(["[-Old-]"], Show("Old", null));
        Assert.Empty(TextDiff.Compare(null, null));
    }

    [Fact]
    public void The_ends_of_lines_do_not_count_as_a_change()
    {
        Assert.True(TextDiff.AreSame("a\r\nb", "a\nb"));
        Assert.Equal(["a", "[+x+]", "b"], Show("a\r\nb", "a\nx\nb"));
        Assert.False(TextDiff.AreSame("a", "A"));
        Assert.True(TextDiff.AreSame(null, ""));
    }

    [Fact]
    public void Text_further_away_from_a_change_is_folded()
    {
        var before = string.Join('\n', Enumerable.Range(1, 20).Select(i => $"line {i}"));

        var parts = TextDiff.Compare(before, before.Replace("line 10\n", "", StringComparison.Ordinal));

        Assert.Equal([(true, 7), (false, 5), (true, 8)], parts.Select(p => (p.Folded, p.Lines.Count)));
        Assert.Equal(["line 8", "line 9", "[-line 10-]", "line 11", "line 12"], parts[1].Lines.Select(Show));
    }

    [Fact]
    public void One_or_two_lines_are_not_worth_folding()
    {
        var part = Assert.Single(TextDiff.Compare("1\n2\n3\n4\n5", "1\n2\n3\n4\n5\nnew"), p => !p.Folded);
        Assert.Equal(3, part.Lines.Count);

        Assert.Equal(6, Assert.Single(TextDiff.Compare("1\n2\n3\n4", "new\n1\n2\n3\n4\nnew")).Lines.Count);
        Assert.Equal(5, Assert.Single(TextDiff.Compare("1\n2\n3\n4", "1\n2\n3\n4\nnew")).Lines.Count);
    }

    // Lines and words of both texts must all be there, whatever the comparison makes of them.
    [Theory]
    [InlineData("a b c\n\nd e f\n\ng", "a c b\n\ng\n\nd e x f")]
    [InlineData("| a | b |\n|---|---|\n| 1 | 2 |", "| a | b | c |\n|---|---|---|\n| 1 | 2 | 3 |")]
    [InlineData("one two  three", " one  two three ")]
    [InlineData("\n\n", "\n")]
    public void Nothing_of_either_text_is_lost(string before, string after)
    {
        var lines = TextDiff.Compare(before, after).SelectMany(p => p.Lines).ToList();

        Assert.Equal(before, Without(lines, Change.Added));
        Assert.Equal(after, Without(lines, Change.Removed));
    }

    private static string Without(IEnumerable<DiffLine> lines, Change change) =>
        string.Join('\n', lines.Where(l => l.Whole != change).Select(l => string.Concat(l.Pieces.Where(p => p.Change != change).Select(p => p.Text))));

    private static IEnumerable<string> Show(string? before, string? after) => TextDiff.Compare(before, after).SelectMany(p => p.Lines).Select(Show);

    private static string Show(DiffLine line) => string.Concat(line.Pieces.Select(p => p.Change switch
    {
        Change.Removed => $"[-{p.Text}-]",
        Change.Added => $"[+{p.Text}+]",
        _ => p.Text,
    }));
}
