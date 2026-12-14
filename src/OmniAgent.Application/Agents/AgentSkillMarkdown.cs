using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;

namespace OmniAgent.Agents;

/// <summary>
/// Reads and writes SKILL.md (https://agentskills.io/specification). Only the YAML event stream is
/// used, with limited nesting and no aliases, so untrusted input cannot exhaust the stack or memory.
/// </summary>
public static class AgentSkillMarkdown
{
    private const int MaxDepth = 16;

    private const int MaxSlugLength = 64;

    private const string Fence = "---";

    public sealed record Frontmatter(string? Name, string? Description, string? Extra);

    public static bool TryParse(string text, out Frontmatter frontmatter, out string body)
    {
        frontmatter = null!;
        body = string.Empty;

        var lines = text.ReplaceLineEndings("\n").Split('\n');

        if (lines[0].TrimStart('﻿').TrimEnd() != Fence)
        {
            return false;
        }

        var end = Array.FindIndex(lines, 1, x => x.TrimEnd() == Fence);

        if (end < 0 || !TryParseFrontmatter(string.Join('\n', lines[1..end]), out frontmatter))
        {
            return false;
        }

        body = string.Join('\n', lines[(end + 1)..]).TrimStart('\n');

        return true;
    }

    public static bool TryParseFrontmatter(string yaml, out Frontmatter frontmatter)
    {
        frontmatter = null!;

        if (yaml.Length > AgentSkillLimits.MaxExtraFrontmatterLength + AgentSkillLimits.MaxDescriptionLength * 2)
        {
            return false;
        }

        var entries = new List<(string Key, string? Value, int Line)>();

        try
        {
            var parser = new Parser(new StringReader(yaml));
            var depth = 0;
            string? key = null;
            var keyLine = 0;

            while (parser.MoveNext())
            {
                var current = parser.Current!;

                if (current is AnchorAlias)
                {
                    return false;
                }

                if (depth == 1 && current is NodeEvent node)
                {
                    if (key == null)
                    {
                        // A block mapping with plain keys keeps every entry on its own lines.
                        if (node is not Scalar scalarKey || scalarKey.Start.Column != 1)
                        {
                            return false;
                        }

                        key = scalarKey.Value;
                        keyLine = (int) scalarKey.Start.Line;
                    }
                    else
                    {
                        entries.Add((key, (node as Scalar)?.Value, keyLine));
                        key = null;
                    }
                }
                else if (depth == 0 && current is Scalar or SequenceStart)
                {
                    return false;
                }

                if (current is MappingStart or SequenceStart)
                {
                    if (++depth > MaxDepth)
                    {
                        return false;
                    }
                }
                else if (current is MappingEnd or SequenceEnd)
                {
                    depth--;
                }
            }
        }
        catch (YamlException)
        {
            return false;
        }

        if (entries.Select(x => x.Key).Distinct().Count() != entries.Count)
        {
            return false;
        }

        var lines = yaml.Split('\n');
        var extra = new StringBuilder();
        string? name = null;
        string? description = null;

        for (var i = 0; i < entries.Count; i++)
        {
            var (key, value, line) = entries[i];

            if (key == "name")
            {
                name = value;
            }
            else if (key == "description")
            {
                description = value;
            }
            else
            {
                var next = i + 1 < entries.Count ? entries[i + 1].Line - 1 : lines.Length;

                foreach (var text in lines[(line - 1)..next])
                {
                    extra.Append(text.TrimEnd('\r')).Append('\n');
                }
            }
        }

        var extraText = extra.ToString().TrimEnd('\n');
        frontmatter = new Frontmatter(name, description, extraText.Length == 0 ? null : extraText);

        return true;
    }

    public static string Format(string name, string? description, string? extraFrontmatter, string body)
    {
        var text = new StringBuilder()
            .Append(Fence).Append('\n')
            .Append("name: ").Append(Quote(ToSlug(name))).Append('\n')
            .Append("description: ").Append(Quote(string.IsNullOrWhiteSpace(description) ? name : description)).Append('\n');

        if (!string.IsNullOrWhiteSpace(extraFrontmatter))
        {
            text.Append(extraFrontmatter.ReplaceLineEndings("\n").TrimEnd('\n')).Append('\n');
        }

        return text.Append(Fence).Append("\n\n").Append(body).ToString();
    }

    /// <summary>
    /// The format allows only lowercase letters, digits and single hyphens in a name.
    /// </summary>
    public static string ToSlug(string name)
    {
        var slug = new StringBuilder();

        foreach (var character in name.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(character))
            {
                slug.Append(character);
            }
            else if (slug.Length > 0 && slug[^1] != '-')
            {
                slug.Append('-');
            }

            if (slug.Length == MaxSlugLength)
            {
                break;
            }
        }

        var result = slug.ToString().TrimEnd('-');

        return result.Length == 0 ? "skill" : result;
    }

    private static string Quote(string value)
    {
        var quoted = new StringBuilder("\"");

        foreach (var character in value)
        {
            quoted.Append(
                character switch
                {
                    '"' => "\\\"",
                    '\\' => "\\\\",
                    '\n' => "\\n",
                    '\r' => "\\r",
                    '\t' => "\\t",
                    _ when char.IsControl(character) => string.Empty,
                    _ => character.ToString()
                }
            );
        }

        return quoted.Append('"').ToString();
    }
}