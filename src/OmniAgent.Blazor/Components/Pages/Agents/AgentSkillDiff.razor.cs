using System;
using System.Collections.Generic;
using Microsoft.AspNetCore.Components;

namespace OmniAgent.Blazor.Components.Pages.Agents;

public partial class AgentSkillDiff
{
    // Above this the line matching is skipped and both texts are shown whole.
    private const long MaxComparisons = 4_000_000;

    [Parameter]
    public string? Before { get; set; }

    [Parameter]
    public string? After { get; set; }

    private List<Line> Lines { get; set; } = [];

    private sealed record Line(char Marker, string Text)
    {
        public string Style => Marker switch
        {
            '+' => "background: rgba(46, 160, 67, 0.18)",
            '-' => "background: rgba(248, 81, 73, 0.18)",
            _ => string.Empty
        };
    }

    protected override void OnParametersSet() => Lines = Compare(Split(Before), Split(After));

    private static string[] Split(string? text) =>
        string.IsNullOrEmpty(text) ? [] : text.ReplaceLineEndings("\n").Split('\n');

    private static List<Line> Compare(string[] before, string[] after)
    {
        var result = new List<Line>();
        var i = 0;
        var j = 0;

        if ((long) before.Length * after.Length <= MaxComparisons)
        {
            // Longest common subsequence of the remaining lines.
            var length = new int[before.Length + 1, after.Length + 1];

            for (var x = before.Length - 1; x >= 0; x--)
            {
                for (var y = after.Length - 1; y >= 0; y--)
                {
                    length[x, y] = before[x] == after[y]
                        ? length[x + 1, y + 1] + 1
                        : Math.Max(length[x + 1, y], length[x, y + 1]);
                }
            }

            while (i < before.Length && j < after.Length)
            {
                if (before[i] == after[j])
                {
                    result.Add(new Line(' ', before[i]));
                    i++;
                    j++;
                }
                else if (length[i + 1, j] >= length[i, j + 1])
                {
                    result.Add(new Line('-', before[i++]));
                }
                else
                {
                    result.Add(new Line('+', after[j++]));
                }
            }
        }

        while (i < before.Length)
        {
            result.Add(new Line('-', before[i++]));
        }

        while (j < after.Length)
        {
            result.Add(new Line('+', after[j++]));
        }

        return result;
    }
}