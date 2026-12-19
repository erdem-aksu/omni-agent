using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using HtmlAgilityPack;

namespace OmniAgent.Agents.Plugins;

public static partial class UntrustedTextConverter
{
    private const string TruncationMarker = "\n[truncated]";

    private static readonly HashSet<string> BlockTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "p", "div", "tr", "li", "ul", "ol", "table", "h1", "h2", "h3", "h4", "h5", "h6", "blockquote", "pre", "hr"
    };

    public static string ToPlainText(string? text, string? html, int maxLength)
    {
        var plain = !string.IsNullOrWhiteSpace(text)
            ? text
            : string.IsNullOrWhiteSpace(html)
                ? string.Empty
                : HtmlToText(html);

        return Truncate(Normalize(plain), maxLength);
    }

    public static string Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        if (value.Length <= maxLength)
        {
            return value;
        }

        var end = maxLength;
        if (char.IsHighSurrogate(value[end - 1]))
        {
            end--;
        }

        return value[..end] + TruncationMarker;
    }

    public static string CleanHeader(string? value, int maxLength) =>
        Truncate(HeaderControlCharacters().Replace(value ?? string.Empty, " ").Trim(), maxLength);

    public static string? CleanOptionalHeader(string? value, int maxLength)
    {
        var cleaned = CleanHeader(value, maxLength);

        return cleaned.Length == 0 ? null : cleaned;
    }

    private static string HtmlToText(string html)
    {
        var document = new HtmlDocument();
        document.LoadHtml(html);

        var removable = document.DocumentNode.SelectNodes("//script|//style|//head|//noscript|//template");
        if (removable != null)
        {
            foreach (var node in removable)
            {
                node.Remove();
            }
        }

        var builder = new StringBuilder();
        AppendNode(document.DocumentNode, builder);

        return HtmlEntity.DeEntitize(builder.ToString());
    }

    private static void AppendNode(HtmlNode node, StringBuilder builder)
    {
        if (node.NodeType == HtmlNodeType.Text)
        {
            builder.Append(node.InnerText);
            return;
        }

        if (node.NodeType == HtmlNodeType.Element && string.Equals(node.Name, "br", StringComparison.OrdinalIgnoreCase))
        {
            builder.Append('\n');
            return;
        }

        var isBlock = node.NodeType == HtmlNodeType.Element && BlockTags.Contains(node.Name);

        if (isBlock)
        {
            builder.Append('\n');
        }

        foreach (var child in node.ChildNodes)
        {
            AppendNode(child, builder);
        }

        if (isBlock)
        {
            builder.Append('\n');
        }
    }

    private static string Normalize(string value)
    {
        var cleaned = ControlCharacters().Replace(value.Replace("\r\n", "\n").Replace('\r', '\n'), " ");
        cleaned = HorizontalWhitespace().Replace(cleaned, " ");
        cleaned = BlankLines().Replace(cleaned, "\n\n");

        return cleaned.Trim();
    }

    [GeneratedRegex(@"[\u0000-\u0009\u000B-\u001F\u007F]")]
    private static partial Regex ControlCharacters();

    [GeneratedRegex(@"[\u0000-\u001F\u007F]")]
    private static partial Regex HeaderControlCharacters();

    [GeneratedRegex(@"[ \t ]+")]
    private static partial Regex HorizontalWhitespace();

    [GeneratedRegex(@"\n[ ]*(\n[ ]*)+")]
    private static partial Regex BlankLines();
}