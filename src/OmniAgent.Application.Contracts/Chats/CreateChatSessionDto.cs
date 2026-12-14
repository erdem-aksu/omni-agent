using System;
using System.Collections.Generic;

namespace OmniAgent.Chats;

public class CreateChatSessionDto
{
    public Guid AgentId { get; set; }

    public ChatSessionMode Mode { get; set; }

    public bool SynthesizeWithCoordinator { get; set; }

    public List<Guid> ParticipantAgentIds { get; set; } = [];
}