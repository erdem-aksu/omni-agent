using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace OmniAgent.Agents;

public static class AgentSkillProposals
{
    public sealed record FileChange(string Path, string? Content);

    /// <summary>
    /// The skill as it would be after approving the proposal.
    /// </summary>
    public static AgentSkillPackageDto Apply(AgentSkillProposal proposal, AgentSkillPackageDto? current)
    {
        var changes = proposal.Files == null ? [] : JsonSerializer.Deserialize<List<FileChange>>(proposal.Files)!;

        return new AgentSkillPackageDto
        {
            Name = current?.Name ?? proposal.Name,
            Description = proposal.Description ?? current?.Description,
            Instructions = proposal.Instructions ?? current?.Instructions ?? string.Empty,
            ExtraFrontmatter = current?.ExtraFrontmatter,
            Files = ApplyFiles(current?.Files ?? [], changes)
        };
    }

    public static List<AgentSkillFileDto> ApplyFiles(IEnumerable<AgentSkillFileDto> files, IEnumerable<FileChange> changes)
    {
        var result = files.ToDictionary(x => x.Path, x => x.Content, StringComparer.Ordinal);

        foreach (var change in changes)
        {
            if (change.Content == null)
            {
                result.Remove(change.Path);
            }
            else
            {
                result[change.Path] = change.Content;
            }
        }

        return result
            .OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
            .Select(x => new AgentSkillFileDto { Path = x.Key, Content = x.Value })
            .ToList();
    }
}