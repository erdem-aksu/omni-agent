using System;
using System.Collections.Generic;
using Volo.Abp.Application.Dtos;

namespace OmniAgent.Chats;

public class ChatSessionDto : AuditedEntityDto<Guid>
{
    public Guid AgentId { get; set; }

    public ChatSessionMode Mode { get; set; }

    public bool SynthesizeWithCoordinator { get; set; }

    public List<Guid> ParticipantAgentIds { get; set; } = [];

    public string AgentName { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public DateTime? LastMessageAt { get; set; }

    public List<ChatSessionMessageDto> Messages { get; set; } = [];
}