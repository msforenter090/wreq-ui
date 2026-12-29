namespace Wreq.Web.Tests;

public class MarkdownRendererTests
{
    [Fact]
    public void Markdown_becomes_html() =>
        Assert.Equal("<p>Use <code>~/a</code> and <strong>this</strong></p>\n", MarkdownRenderer.ToHtml("Use `~/a` and **this**").Value);

    [Theory]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("a <img src=x onerror=alert(1)> b")]
    public void Raw_html_is_shown_as_text(string markdown)
    {
        var html = MarkdownRenderer.ToHtml(markdown).Value;

        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<img", html, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("[x](javascript:alert(1))")]
    [InlineData("[x](JaVaScRiPt:alert(1))")]
    [InlineData("[x](java&#115;cript:alert(1))")]
    [InlineData("<javascript:alert(1)>")]
    [InlineData("[x][r]\n\n[r]: javascript:alert(1)")]
    [InlineData("![x](https://example.com/pixel.png)")]
    [InlineData("[x](data:text/html,hi)")]
    public void Unsafe_links_and_images_lose_their_target(string markdown)
    {
        var html = MarkdownRenderer.ToHtml(markdown).Value;

        Assert.DoesNotContain("<img", html, StringComparison.Ordinal);
        Assert.Contains("href=\"\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Web_links_keep_their_target() =>
        Assert.Contains("href=\"https://example.com/\"", MarkdownRenderer.ToHtml("[x](https://example.com/)").Value, StringComparison.Ordinal);
}
