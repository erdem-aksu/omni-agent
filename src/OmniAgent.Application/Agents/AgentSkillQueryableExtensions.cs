using System;
using System.Linq;

namespace OmniAgent.Agents;

public static class AgentSkillQueryableExtensions
{
    // Filtering by owner also drops attachments left over from a previous agent owner.
    public static IQueryable<AgentSkillAttachmentDto> ToSkillDtos(
        this IQueryable<AgentSkillAttachment> attachments,
        Guid agentId,
        Guid ownerId) =>
        attachments
            .Where(x => x.AgentId == agentId && x.Skill.UserId == ownerId)
            .OrderBy(x => x.Skill.Name)
            .Select(
                x => new AgentSkillAttachmentDto
                {
                    SkillId = x.SkillId,
                    UserId = x.Skill.UserId,
                    Name = x.Skill.Name,
                    Description = x.Skill.Description,
                    Instructions = x.Skill.Instructions,
                    Version = x.Skill.ConcurrencyStamp,
                    Files = x.Skill.Files
                        .OrderBy(f => f.Path)
                        .Select(f => new AgentSkillFileInfoDto { Path = f.Path, Length = f.Length })
                        .ToList()
                }
            );
}