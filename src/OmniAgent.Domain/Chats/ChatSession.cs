using System;
using System.Collections.Generic;
using OmniAgent.Agents;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.Identity;

namespace OmniAgent.Chats;

public class ChatSession : FullAuditedAggregateRoot<Guid>
{
    public Guid UserId { get; set; }

    public Guid AgentId { get; set; }

    public ChatSessionMode Mode { get; set; }

    public bool SynthesizeWithCoordinator { get; set; }

    public string Title { get; set; } = string.Empty;

    public DateTime? LastMessageAt { get; set; }

    [DisableAuditing]
    public string? Summary { get; set; }

    public DateTime? SummarizedUntil { get; set; }

    public IdentityUser User { get; set; } = null!;

    public Agent Agent { get; set; } = null!;

    public ICollection<ChatSessionMessage> Messages { get; set; } = new List<ChatSessionMessage>();

    public ICollection<ChatSessionParticipant> Participants { get; set; } = new List<ChatSessionParticipant>();

    public ChatSession()
    {
    }

    public ChatSession(Guid id) : base(id)
    {
    }
}