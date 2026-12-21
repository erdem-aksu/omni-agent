using System;
using System.Collections.Generic;

namespace OmniAgent.Agents;

/// <summary>
/// Starts the run of a chat message without an automation: the chat session is the trigger and the
/// target agent is the one that received the message.
/// </summary>
public class ChatRunStartInput
{
    public Guid AgentId { get; set; }

    public Guid OwnerUserId { get; set; }

    public Guid ChatSessionId { get; set; }

    public Dictionary<string, string?> EventData { get; set; } = [];
}
