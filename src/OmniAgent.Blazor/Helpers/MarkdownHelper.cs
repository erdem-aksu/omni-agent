using System.Text.RegularExpressions;
using System.Web;
using Ganss.Xss;
using Markdig;
using Microsoft.AspNetCore.Components;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Blazor.Helpers;

public class MarkdownHelper : IScopedDependency
{
    private readonly MarkdownPipeline _pipeline;
    private readonly MarkdownPipeline _streamingPipeline;
    private readonly HtmlSanitizer _sanitizer;
    private static readonly Regex LinkRegex = new(@"<a\s+href=[""'](?!#)([^""']*)[""']([^>]*)>", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public MarkdownHelper()
    {
        _pipeline = new MarkdownPipelineBuilder()
            .UseAdvancedExtensions()
            .UseSoftlineBreakAsHardlineBreak()
            .Build();

        _streamingPipeline = new MarkdownPipelineBuilder()
            .UseEmphasisExtras()
            .UsePipeTables()
            .UseSoftlineBreakAsHardlineBreak()
            .Build();

        _sanitizer = new HtmlSanitizer();
        _sanitizer.AllowedTags.Clear();
        _sanitizer.AllowedTags.UnionWith(
            [
                "p", "br", "strong", "b", "em", "i", "u", "del", "s", "strike",
                "h1", "h2", "h3", "h4", "h5", "h6", "ul", "ol", "li", "dl", "dt", "dd",
                "blockquote", "pre", "code", "hr", "table", "thead", "tbody", "tr", "th", "td",
                "a", "img", "sup", "sub", "small", "mark"
            ]
        );
        _sanitizer.AllowedAttributes.Clear();
        _sanitizer.AllowedAttributes.UnionWith(["href", "title", "alt", "src", "target", "rel", "id", "class"]);
        _sanitizer.AllowedSchemes.Clear();
        _sanitizer.AllowedSchemes.UnionWith(["http", "https"]);
    }

    public MarkupString ConvertToHtml(string markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return new MarkupString(string.Empty);
        }

        try
        {
            var html = Markdown.ToHtml(markdown, _pipeline);
            html = _sanitizer.Sanitize(html);
            html = LinkRegex.Replace(html, @"<a href=""$1"" target=""_blank"" rel=""noopener noreferrer""$2>");
            return new MarkupString(html);
        }
        catch
        {
            return new MarkupString(HttpUtility.HtmlEncode(markdown).Replace("\n", "<br>"));
        }
    }

    public MarkupString ConvertToHtmlForStreaming(string markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return new MarkupString(string.Empty);
        }

        try
        {
            var html = Markdown.ToHtml(markdown, _streamingPipeline);
            html = _sanitizer.Sanitize(html);
            html = LinkRegex.Replace(html, @"<a href=""$1"" target=""_blank"" rel=""noopener noreferrer""$2>");
            return new MarkupString(html);
        }
        catch
        {
            return new MarkupString(HttpUtility.HtmlEncode(markdown).Replace("\n", "<br>"));
        }
    }
}