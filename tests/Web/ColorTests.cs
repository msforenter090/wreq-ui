using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Wreq.Web.Graph;

namespace Wreq.Web.Tests;

/// <summary>REQ-30: every color has a light and a dark value, and everything can be read in both.</summary>
public sealed partial class ColorTests
{
    private static readonly string _css = File.ReadAllText(PathOf("../../src/Wreq.Web/wwwroot/app.css"));
    private static readonly Dictionary<string, (string Light, string Dark)> _colors = Declaration().Matches(_css)
        .ToDictionary(m => m.Groups["name"].Value, m => (m.Groups["light"].Value, m.Groups["dark"].Value));

    [Fact]
    public void Colors_are_only_where_they_get_their_names()
    {
        var rest = Comment().Replace(Declaration().Replace(_css, ""), "");

        Assert.True(_colors.Count >= 10);
        Assert.DoesNotMatch(@"#[0-9a-fA-F]{3,8}\b|\b(rgb|hsl|oklch|color-mix)a?\(|:\s*(white|black|red|gray|grey)\b", rest);
    }

    // The browser says nothing about a name that does not exist. Lengths have names too, and pages can set them.
    [Fact]
    public void Every_name_that_is_used_exists()
    {
        var pages = Directory.EnumerateFiles(PathOf("../../src/Wreq.Web/Components"), "*.razor", SearchOption.AllDirectories);
        var names = pages.Select(File.ReadAllText).Append(_css).SelectMany(text => Name().Matches(text)).Select(name => name.Groups[1].Value).ToHashSet();

        Assert.All(UsedName().Matches(_css), use => Assert.Contains(use.Groups[1].Value, names));
    }

    // 4.5 is what WCAG 2.2 asks for text, and 3 for the frame of a field.
    [Theory]
    [InlineData("text", "page", 4.5)]
    [InlineData("text", "surface", 4.5)]
    [InlineData("text", "hover", 4.5)]
    [InlineData("text", "problem", 4.5)]
    [InlineData("text", "done", 4.5)]
    [InlineData("muted", "page", 4.5)]
    [InlineData("muted", "surface", 4.5)]
    [InlineData("muted", "hover", 4.5)]
    [InlineData("accent", "page", 4.5)]
    [InlineData("accent", "surface", 4.5)]
    [InlineData("accent", "hover", 4.5)]
    [InlineData("on-accent", "accent", 4.5)]
    [InlineData("danger", "surface", 4.5)]
    [InlineData("danger", "page", 4.5)]
    [InlineData("danger", "hover", 4.5)]
    [InlineData("on-danger", "danger", 4.5)]
    [InlineData("danger", "problem", 4.5)]
    [InlineData("added", "done", 4.5)]
    [InlineData("control-line", "page", 3)]
    [InlineData("control-line", "surface", 3)]
    public void Everything_can_be_read(string front, string back, double least)
    {
        Assert.InRange(Contrast(_colors[front].Light, _colors[back].Light), least, 21);
        Assert.InRange(Contrast(_colors[front].Dark, _colors[back].Dark), least, 21);
    }

    // It is always dark, so only the dark values count. The script asks for the colors by their names.
    [Fact]
    public void Everything_can_be_seen_in_the_3D_view()
    {
        var script = File.ReadAllText(PathOf("../../src/Wreq.Web/Components/Pages/GraphView.razor.js"));
        var paths = Enumerable.Range(0, GraphData.Colors).Select(path => $"path-{path}").ToList();

        Assert.Equal(paths, _colors.Keys.Where(name => name.StartsWith("path-", StringComparison.Ordinal)));
        Assert.Contains($"[{string.Join(", ", Enumerable.Range(0, GraphData.Colors))}].map(path => color(`path-${{path}}`))", script, StringComparison.Ordinal);
        Assert.All(["space", "dimmed", "middle", "suspect-line", "cross-line", "tree-line"], name =>
        {
            Assert.Contains($"\"{name}\"", script, StringComparison.Ordinal);
            Assert.Contains(name, _colors.Keys);
        });
        Assert.All([.. paths, "middle", "suspect-line", "cross-line", "tree-line"], name => Assert.InRange(Contrast(_colors[name].Dark, _colors["space"].Dark), 3, 21));
        Assert.InRange(Contrast(_colors["text"].Dark, _colors["space"].Dark), 4.5, 21);

        // What is dimmed must not look like the rest, and can still be seen.
        Assert.InRange(Contrast(_colors["dimmed"].Dark, _colors["space"].Dark), 1.3, 2);
    }

    private static double Contrast(string one, string other)
    {
        var (a, b) = (Luminance(one), Luminance(other));
        return (Math.Max(a, b) + .05) / (Math.Min(a, b) + .05);
    }

    private static double Luminance(string hex)
    {
        return (.2126 * Part(1)) + (.7152 * Part(3)) + (.0722 * Part(5));

        double Part(int start)
        {
            var value = int.Parse(hex.AsSpan(start, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;
            return value <= .04045 ? value / 12.92 : Math.Pow((value + .055) / 1.055, 2.4);
        }
    }

    private static string PathOf(string file, [CallerFilePath] string here = "") => Path.Combine(Path.GetDirectoryName(here)!, file);

    [GeneratedRegex(@"--(?<name>[\w-]+): light-dark\((?<light>#[0-9a-f]{6,8}), (?<dark>#[0-9a-f]{6,8})\);")]
    private static partial Regex Declaration();

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex Comment();

    [GeneratedRegex(@"--([\w-]+): ")]
    private static partial Regex Name();

    [GeneratedRegex(@"var\(--([\w-]+)\)")]
    private static partial Regex UsedName();
}
