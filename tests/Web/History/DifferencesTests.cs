using Wreq.Web.History;

namespace Wreq.Web.Tests.History;

public sealed class DifferencesTests
{
    [Theory]
    [InlineData("", "", "")]
    [InlineData("a b c", "a b c", "")]
    [InlineData("a b c", "a x c", "1-2 1-2")]
    [InlineData("a b c", "a c", "1-2 1-1")]
    [InlineData("a c", "a b c", "1-1 1-2")]
    [InlineData("", "a b", "0-0 0-2")]
    [InlineData("a b", "", "0-2 0-0")]
    [InlineData("a a", "a a a", "2-2 2-3")]
    [InlineData("a b c d e", "x b c e f", "0-1 0-1, 3-4 3-3, 5-5 4-5")]
    public void Only_what_is_different_is_found(string before, string after, string found) =>
        Assert.Equal(found, string.Join(", ", Differences.Between(Split(before), Split(after)).Select(d => $"{d.Start}-{d.End} {d.NewStart}-{d.NewEnd}")));

    // Compared with a slow way to count the fewest edits, which is simple enough to be believed.
    [Fact]
    public void There_is_no_shorter_way_from_one_to_the_other()
    {
        var random = new Random(7);
        for (var i = 0; i < 2000; i++)
        {
            var (before, after) = (Any(random), Any(random));

            var found = Differences.Between(before, after);

            var (rebuilt, done) = (new List<string>(), 0);
            foreach (var part in found)
            {
                Assert.Equal(before[done..part.Start], after[rebuilt.Count..part.NewStart]);
                rebuilt.AddRange(before[done..part.Start]);
                rebuilt.AddRange(after[part.NewStart..part.NewEnd]);
                done = part.End;
            }

            rebuilt.AddRange(before[done..]);
            Assert.Equal(after, rebuilt);
            Assert.Equal(before.Length + after.Length - (2 * LongestCommon(before, after)), found.Sum(part => part.End - part.Start + part.NewEnd - part.NewStart));
        }
    }

    [Fact]
    public void Too_many_differences_are_one()
    {
        string[] before = ["same", .. Enumerable.Range(0, 2000).Select(number => $"old {number}"), "middle", "x", "same"];
        string[] after = ["same", .. Enumerable.Range(0, 2000).Select(number => $"new {number}"), "middle", "y", "same"];

        Assert.Equal([new Difference(1, 2003, 1, 2003)], Differences.Between(before, after));
    }

    private static string[] Split(string words) => words.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private static string[] Any(Random random) => [.. Enumerable.Range(0, random.Next(12)).Select(_ => ((char)('a' + random.Next(4))).ToString())];

    private static int LongestCommon(string[] before, string[] after)
    {
        var longest = new int[before.Length + 1, after.Length + 1];
        for (var i = 1; i <= before.Length; i++)
        {
            for (var j = 1; j <= after.Length; j++)
            {
                longest[i, j] = before[i - 1] == after[j - 1] ? longest[i - 1, j - 1] + 1 : Math.Max(longest[i - 1, j], longest[i, j - 1]);
            }
        }

        return longest[before.Length, after.Length];
    }
}
