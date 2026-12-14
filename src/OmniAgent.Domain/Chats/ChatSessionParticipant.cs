using System;
using OmniAgent.Agents;
using Volo.Abp.Domain.Entities.Auditing;

namespace OmniAgent.Chats;

public class ChatSessionParticipant : CreationAuditedAggregateRoot<Guid>
{
    public Guid ChatSessionId { get; set; }

    public Guid AgentId { get; set; }

    public ChatSession ChatSession { get; set; } = null!;

    public Agent Agent { get; set; } = null!;

    public ChatSessionParticipant()
    {
    }

    public ChatSessionParticipant(Guid id) : base(id)
    {
    }
}