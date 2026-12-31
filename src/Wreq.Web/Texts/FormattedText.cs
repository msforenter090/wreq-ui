using Markdig;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Renderers.Html.Inlines;
using Markdig.Syntax;
using Microsoft.AspNetCore.Components;

namespace Wreq.Web.Texts;

/// <summary>A heading in a text, and the place in the page that a link can lead to.</summary>
public sealed record TextPart(int Level, string Words, string Id);

/// <summary>
/// A Markdown text as it is shown. This is the only place that makes HTML from a text, so it is made safe here and nowhere
/// else (REQ-16). The browser would not run a script in it either: see <see cref="WebApp"/>.
/// </summary>
/// <param name="Parts">Its headings, when they were asked for.</param>
public sealed record FormattedText(MarkupString Html, IReadOnlyList<TextPart> Parts)
{
    private const int LowestLevel = 6;

    // Only what is needed: some extensions let a text choose the attributes of an element.
    private static readonly MarkdownPipeline _pipeline = new MarkdownPipelineBuilder().DisableHtml().UsePipeTables().UseAutoLinks().Build();

    /// <param name="topLevel">The level of its highest heading. In the page, it is below other headings.</param>
    /// <param name="ids">Gives each heading a place that a link can lead to, unless null.</param>
    public static FormattedText Of(string markdown, int topLevel, PartIds? ids = null)
    {
        MarkdownDocument document;
        try
        {
            document = Markdown.Parse(markdown, _pipeline);
        }
        catch (ArgumentException)
        {
            // Lists and quotations in each other, more than a hundred levels deep. The text can still be read as it was typed.
            return new(new($"<pre>{System.Net.WebUtility.HtmlEncode(markdown)}</pre>"), []);
        }

        var headings = document.Descendants<HeadingBlock>().ToList();
        var parts = new List<TextPart>();
        var raised = topLevel - headings.Select(heading => heading.Level).DefaultIfEmpty(topLevel).Min();
        foreach (var heading in headings)
        {
            heading.Level = Math.Min(heading.Level + raised, LowestLevel);
            if (ids is not null)
            {
                var words = WordsOf(heading);
                var id = ids.Next(words);
                heading.GetAttributes().Id = id;
                parts.Add(new TextPart(heading.Level, words, id));
            }
        }

        using var html = new StringWriter();
        Render(document, new HtmlRenderer(html));
        return new(new(html.ToString()), parts);
    }

    private static string WordsOf(HeadingBlock heading)
    {
        using var text = new StringWriter();
        if (heading.Inline is not null)
        {
            Render(heading.Inline, new HtmlRenderer(text) { EnableHtmlForInline = false, EnableHtmlEscape = false });
        }

        return text.ToString();
    }

    private static void Render(MarkdownObject part, HtmlRenderer renderer)
    {
        _pipeline.Setup(renderer);
        renderer.ObjectRenderers.ReplaceOrAdd<LinkInlineRenderer>(new SafeLinks());
        renderer.ObjectRenderers.ReplaceOrAdd<AutolinkInlineRenderer>(new SafeAutolinks());
        renderer.Render(part);
        renderer.Writer.Flush();
    }
}
