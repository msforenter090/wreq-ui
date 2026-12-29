using Markdig;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Microsoft.AspNetCore.Components;

namespace Wreq.Web;

/// <param name="Id">The id of its element, so a link can lead to it.</param>
/// <param name="Level">1 for the highest, up to 6.</param>
public sealed record Heading(string Id, int Level, string Text);

/// <summary>Turns the Markdown of an item into HTML that is safe to show: no raw HTML, and only web and mail links.</summary>
public static class MarkdownRenderer
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().DisableHtml().UsePipeTables().UseTaskLists().Build();

    public static MarkupString ToHtml(string? markdown) => new(Parse(markdown).ToHtml(Pipeline));

    /// <summary>Also lists the headings, for a table of contents.</summary>
    /// <param name="idPrefix">Starts the ids of the headings. They are numbers and not made from the text, which could give an id the page already uses.</param>
    public static (MarkupString Html, IReadOnlyList<Heading> Headings) WithHeadings(string? markdown, string idPrefix)
    {
        var document = Parse(markdown);
        var headings = new List<Heading>();
        foreach (var block in document.Descendants<HeadingBlock>())
        {
            var text = string.Concat((block.Inline?.Descendants<LeafInline>() ?? []).Select(i => i switch
            {
                LiteralInline literal => literal.Content.ToString(),
                CodeInline code => code.Content,
                LineBreakInline => " ",
                _ => "",
            }));
            if (!string.IsNullOrWhiteSpace(text))
            {
                var id = $"{idPrefix}-{headings.Count + 1}";
                block.GetAttributes().Id = id;
                headings.Add(new Heading(id, block.Level, text));
            }
        }

        return (new MarkupString(document.ToHtml(Pipeline)), headings);
    }

    private static MarkdownDocument Parse(string? markdown)
    {
        var document = Markdown.Parse(markdown ?? "", Pipeline);
        foreach (var link in document.Descendants<LinkInline>())
        {
            if (link.IsImage || !IsSafe(link.GetDynamicUrl?.Invoke() ?? link.Url))
            {
                // Images would make the browser call another server just by opening an item.
                link.IsImage = false;
                link.GetDynamicUrl = null;
                link.Url = "";
            }
        }

        foreach (var link in document.Descendants<AutolinkInline>().Where(l => !l.IsEmail && !IsSafe(l.Url)))
        {
            link.Url = "";
        }

        return document;
    }

    private static bool IsSafe(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is ("http" or "https" or "mailto");
}
