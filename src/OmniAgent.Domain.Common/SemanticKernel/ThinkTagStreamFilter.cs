using System;
using System.Linq;
using System.Text;

namespace OmniAgent.SemanticKernel;

public class ThinkTagStreamFilter
{
    private static readonly string[] OpenTags = ["<thinking>", "<think>", "<tool_call>", "<reasoning>"];

    private readonly StringBuilder _pending = new();
    private string? _closeTag;

    public string Push(string chunk)
    {
        _pending.Append(chunk);

        var text = _pending.ToString();
        var output = new StringBuilder();
        var position = 0;

        while (true)
        {
            if (_closeTag == null)
            {
                var (index, tag) = FindOpenTag(text, position);

                if (tag != null)
                {
                    output.Append(text, position, index - position);
                    position = index + tag.Length;
                    _closeTag = tag.Insert(1, "/");
                    continue;
                }

                var keep = GetPartialOpenTagLength(text, position);

                output.Append(text, position, text.Length - position - keep);
                position = text.Length - keep;
                break;
            }

            var closeIndex = text.IndexOf(_closeTag, position, StringComparison.OrdinalIgnoreCase);

            if (closeIndex >= 0)
            {
                position = closeIndex + _closeTag.Length;
                _closeTag = null;
                continue;
            }

            position = Math.Max(position, text.Length - (_closeTag.Length - 1));
            break;
        }

        _pending.Clear().Append(text, position, text.Length - position);

        return output.ToString();
    }

    public string Flush()
    {
        var rest = _closeTag == null ? _pending.ToString() : string.Empty;

        _pending.Clear();
        _closeTag = null;

        return rest;
    }

    private static (int Index, string? Tag) FindOpenTag(string text, int start)
    {
        var best = (Index: -1, Tag: (string?) null);

        foreach (var tag in OpenTags)
        {
            var index = text.IndexOf(tag, start, StringComparison.OrdinalIgnoreCase);

            if (index >= 0 && (best.Tag == null || index < best.Index))
            {
                best = (index, tag);
            }
        }

        return best;
    }

    private static int GetPartialOpenTagLength(string text, int start)
    {
        var longest = OpenTags.Max(x => x.Length) - 1;

        for (var length = Math.Min(longest, text.Length - start); length > 0; length--)
        {
            var tail = text.AsSpan(text.Length - length);

            foreach (var tag in OpenTags)
            {
                if (tag.AsSpan().StartsWith(tail, StringComparison.OrdinalIgnoreCase))
                {
                    return length;
                }
            }
        }

        return 0;
    }
}