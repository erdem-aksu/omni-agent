using System;
using System.Collections.Generic;
using System.Linq;

namespace OmniAgent.Nodes;

public static class NodeTags
{
    public static List<string> Normalize(IEnumerable<string?>? tags) =>
        tags?
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x!.Trim().ToLowerInvariant())
            .Distinct()
            .ToList()
        ?? [];

    public static List<string> Parse(string? tags) =>
        Normalize(tags?.Split(',', StringSplitOptions.RemoveEmptyEntries));

    public static bool AreValid(List<string>? tags) =>
        tags == null || (tags.Count <= NodeConsts.MaxTags && tags.All(x => x.Length <= NodeConsts.MaxTagLength));
}