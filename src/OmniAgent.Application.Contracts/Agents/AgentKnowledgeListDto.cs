using System;
using Volo.Abp.Application.Dtos;

namespace OmniAgent.Agents;

public class AgentKnowledgeListDto : AuditedEntityDto<Guid>
{
    public string Title { get; set; } = null!;

    public int ChunkSize { get; set; }

    public int VectorSize { get; set; }
}