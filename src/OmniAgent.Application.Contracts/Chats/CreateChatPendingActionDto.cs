using System;

namespace OmniAgent.Chats;

public class CreateChatPendingActionDto
{
    public Guid ChatSessionId { get; set; }

    public Guid RequestedByAgentId { get; set; }

    public string ActionType { get; set; } = null!;

    public string Title { get; set; } = null!;

    public string ParametersJson { get; set; } = "{}";
}