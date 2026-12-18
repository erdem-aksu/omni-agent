using System;
using System.Collections.Generic;

namespace OmniAgent.Chats;

public class ChatSessionRegistrationDto
{
    public Guid SessionId { get; set; }

    public List<Guid> AgentIds { get; set; } = [];
}