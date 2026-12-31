using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Wreq.Web.Texts;

namespace Wreq.Web.Tests.Texts;

/// <summary>What a browser would make of a text.</summary>
public sealed class FormattedTextTests
{
    [Fact]
    public void Markdown_is_formatted()
    {
        var html = Html("**bold** and `code`\n\n- one\n- two\n\n1. first\n\n| A | B |\n|---|---|\n| 1 | 2 |\n\n```\n<b> & x\n```\n\n> said");

        Assert.Equal("bold", html.QuerySelector("strong")!.TextContent);
        Assert.Equal("code", html.QuerySelector("p code")!.TextContent);
        Assert.Equal(["one", "two"], html.QuerySelectorAll("ul li").Select(li => li.TextContent));
        Assert.Equal("first", html.QuerySelector("ol li")!.TextContent);
        Assert.Equal(["A", "B", "1", "2"], html.QuerySelectorAll("table th, table td").Select(cell => cell.TextContent));
        Assert.Equal("<b> & x\n", html.QuerySelector("pre code")!.TextContent);
        Assert.Equal("said", html.QuerySelector("blockquote")!.TextContent.Trim());
    }

    // AC-22
    [Theory]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("<img src=x onerror=alert(1)>")]
    [InlineData("word <b onclick=alert(1)>bold</b> word")]
    [InlineData("<div>\n\n<iframe src=\"https://example.org\"></iframe>\n\n</div>")]
    [InlineData("<!-- a comment -->")]
    public void HTML_is_shown_as_it_was_typed(string text)
    {
        var html = Html(text);

        Assert.All(html.QuerySelectorAll("*"), element => Assert.Equal("p", element.LocalName));
        Assert.Equal(text.ReplaceLineEndings("").Replace(" ", ""), html.TextContent.ReplaceLineEndings("").Replace(" ", ""));
    }

    // AC-22
    [Theory]
    [InlineData("[words](https://example.org/a?b=1&c=%22)", "https://example.org/a?b=1&c=%22", "words")]
    [InlineData("[words](HTTP://example.org)", "http://example.org/", "words")]
    [InlineData("[words](mailto:ana@example.org)", "mailto:ana@example.org", "words")]
    [InlineData("<https://example.org/>", "https://example.org/", "https://example.org/")]
    [InlineData("<ana@example.org>", "mailto:ana@example.org", "ana@example.org")]
    [InlineData("https://example.org/", "https://example.org/", "https://example.org/")]
    [InlineData("[words][1]\n\n[1]: https://example.org/", "https://example.org/", "words")]
    [InlineData("[words](javascript:alert(1))", null, "words")]
    [InlineData("[words](JavaScript:alert(1))", null, "words")]
    [InlineData("[words](&#106;avascript:alert(1))", null, "words")]
    [InlineData("[words](<java\tscript:alert(1)>)", null, "words")]
    [InlineData("[words](< javascript:alert(1)>)", null, "words")]
    [InlineData("<javascript:alert(1)>", null, "javascript:alert(1)")]
    [InlineData("[words][1]\n\n[1]: javascript:alert(1)", null, "words")]
    [InlineData("[words](data:text/html,x)", null, "words")]
    [InlineData("[words](file:///etc/passwd)", null, "words")]
    [InlineData("[words](/account)", null, "words")]
    [InlineData("[words](//example.org)", null, "words")]
    [InlineData("[words](#part)", null, "words")]
    [InlineData("![words](https://example.org/x.png)", null, "words")]
    [InlineData("![](https://example.org/x.png)", null, "https://example.org/x.png")]
    [InlineData("[](https://example.org/)", "https://example.org/", "https://example.org/")]
    [InlineData("[![words](https://example.org/x.png)](https://example.org/)", "https://example.org/", "words")]
    public void Links_lead_only_to_the_web_and_to_mail(string text, string? target, string words)
    {
        var html = Html(text);

        var link = Assert.Single(html.QuerySelectorAll("a"));
        Assert.Equal((target, words), (link.GetAttribute("href"), link.TextContent));
        Assert.Equal(target is null ? [] : ["href", "rel", "target"], link.Attributes.Select(attribute => attribute.Name).Order());
        Assert.Empty(html.QuerySelectorAll("img"));
    }

    // A quotation mark must not end the attribute it is in.
    [Fact]
    public void An_address_cannot_add_attributes()
    {
        var link = Html("""[words](<https://example.org/"onclick="alert(1)> "title"onclick="x")""").QuerySelector("a");

        Assert.True(link is null || link.Attributes.All(attribute => attribute.Name is "href" or "rel" or "target"));
        Assert.Empty(Html("""<https://example.org/"onclick="alert(1)>""").QuerySelectorAll("[onclick]"));
    }

    [Theory]
    [InlineData("# One\n\n### Two\n\n# Three", "h3 h5 h3")]
    [InlineData("## One\n\n### Two", "h3 h4")]
    [InlineData("###### One", "h3")]
    [InlineData("# One\n\n###### Two", "h3 h6")]
    [InlineData("One\n===\n\nTwo\n---", "h3 h4")]
    public void The_highest_heading_gets_the_level_that_fits_the_page(string text, string levels) =>
        Assert.Equal(levels, string.Join(' ', Html(text).QuerySelectorAll("h1, h2, h3, h4, h5, h6").Select(heading => heading.LocalName)));

    // AC-53
    [Fact]
    public void Headings_get_places_that_links_can_lead_to()
    {
        var ids = new PartIds();
        var text = FormattedText.Of("# Known *weak* `spots` & <more>\n\n## Über uns!\n\n## Über uns?\n\n## ???", 3, ids);

        Assert.Equal(
            [
                new(3, "Known weak spots & <more>", "part-known-weak-spots-more"),
                new(4, "Über uns!", "part-über-uns"),
                new(4, "Über uns?", "part-über-uns-2"),
                new TextPart(4, "???", "part-"),
            ],
            text.Parts);
        Assert.Equal(text.Parts.Select(part => part.Id), Parse(text).QuerySelectorAll("[id]").Select(heading => heading.Id));
        Assert.Equal("part-über-uns-3", Assert.Single(FormattedText.Of("# Über uns", 3, ids).Parts).Id);
    }

    [Fact]
    public void Headings_have_no_ids_when_nobody_asks_for_them()
    {
        var text = FormattedText.Of("# One", 3);

        Assert.Empty(text.Parts);
        Assert.Empty(Parse(text).QuerySelectorAll("[id]"));
    }

    // The library refuses such a text, and the page would be gone.
    [Fact]
    public void A_text_that_is_too_deep_is_shown_as_it_was_typed()
    {
        var text = new string('>', 5000) + " <b>deep</b>";

        Assert.Equal(text, Html(text).QuerySelector("pre")!.TextContent);
    }

    private static IElement Html(string markdown) => Parse(FormattedText.Of(markdown, 3));

    private static IElement Parse(FormattedText text) => new HtmlParser().ParseDocument(text.Html.Value).Body!;
}
