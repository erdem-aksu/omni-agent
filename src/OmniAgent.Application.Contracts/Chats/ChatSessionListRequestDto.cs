using System;
using OmniAgent.Data;

namespace OmniAgent.Chats;

public class ChatSessionListRequestDto : PagedListRequestDto
{
    public Guid? AgentId { get; set; }

    public ChatSessionMode? Mode { get; set; }

    public bool OwnedOnly { get; set; }
}