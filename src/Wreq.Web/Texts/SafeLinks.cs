using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax.Inlines;

namespace Wreq.Web.Texts;

/// <summary>Links lead only to the web and to mail. All others, and images, are links without a target (REQ-16).</summary>
internal sealed class SafeLinks : HtmlObjectRenderer<LinkInline>
{
    protected override void Write(HtmlRenderer renderer, LinkInline link)
    {
        // The words of an image in a link belong to that link. HTML has no links in links.
        if (!renderer.EnableHtmlForInline || (link.IsImage && link.Parent?.FindParentOfType<LinkInline>().Any() == true))
        {
            renderer.WriteChildren(link);
            return;
        }

        renderer.Write(StartOf(link.IsImage ? null : link.Url));
        if (link.FirstChild is null)
        {
            renderer.WriteEscape(link.Url);
        }
        else
        {
            renderer.WriteChildren(link);
        }

        renderer.Write("</a>");
    }

    public static string StartOf(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var target)
        && (target.Scheme == Uri.UriSchemeHttp || target.Scheme == Uri.UriSchemeHttps || target.Scheme == Uri.UriSchemeMailto)
            ? $"""<a href="{System.Net.WebUtility.HtmlEncode(target.AbsoluteUri)}" target="_blank" rel="noopener noreferrer">"""
            : "<a>";
}

/// <summary>The same for an address that is written in angle brackets.</summary>
internal sealed class SafeAutolinks : HtmlObjectRenderer<AutolinkInline>
{
    protected override void Write(HtmlRenderer renderer, AutolinkInline link)
    {
        if (!renderer.EnableHtmlForInline)
        {
            renderer.Write(link.Url);
            return;
        }

        renderer.Write(SafeLinks.StartOf(link.IsEmail ? "mailto:" + link.Url : link.Url)).WriteEscape(link.Url).Write("</a>");
    }
}
