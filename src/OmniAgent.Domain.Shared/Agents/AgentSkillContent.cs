using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace OmniAgent.Agents;

/// <summary>
/// Checks for skill content, all of which is treated as untrusted.
/// </summary>
public static class AgentSkillContent
{
    public const string SkillFileName = "SKILL.md";

    private static readonly char[] InvalidPathCharacters = ['\\', ':', '<', '>', '"', '|', '?', '*'];

    public static bool IsValidPath(string? path)
    {
        if (string.IsNullOrEmpty(path)
            || path.Length > AgentSkillLimits.MaxPathLength
            || path.IndexOfAny(InvalidPathCharacters) >= 0
            || path.Any(x => char.IsControl(x) || char.GetUnicodeCategory(x) == UnicodeCategory.Format)
            || path.Equals(SkillFileName, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var segments = path.Split('/');

        // A trailing dot or space also covers "." and "..".
        return segments.Length <= AgentSkillLimits.MaxPathDepth
               && segments.All(x => x.Length > 0 && x[0] != ' ' && x[^1] is not ('.' or ' '));
    }

    /// <summary>
    /// Paths must be unique regardless of case, and a file cannot also be a folder.
    /// </summary>
    public static bool HasPathConflict(IReadOnlyCollection<string> paths)
    {
        var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (paths.Any(x => !files.Add(x)))
        {
            return true;
        }

        foreach (var path in files)
        {
            for (var i = path.IndexOf('/'); i >= 0; i = path.IndexOf('/', i + 1))
            {
                if (files.Contains(path[..i]))
                {
                    return true;
                }
            }
        }

        return false;
    }

    public static bool IsText(string content) =>
        !content.Any(x => char.IsControl(x) && x is not ('\t' or '\r' or '\n' or '\f'));

    /// <summary>
    /// Characters that are invisible or reorder text could hide instructions from a reviewer.
    /// </summary>
    public static bool HasHiddenCharacters(string content) =>
        content.EnumerateRunes().Any(
            x => Rune.GetUnicodeCategory(x) == UnicodeCategory.Format && x.Value is not (0x200D or 0xFEFF)
        );

    public static int GetLength(string content) => Encoding.UTF8.GetByteCount(content);
}