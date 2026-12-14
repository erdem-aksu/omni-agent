using System;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities.Auditing;

namespace OmniAgent.Chats;

[DisableAuditing]
public class ChatSessionMessage : CreationAuditedAggregateRoot<Guid>
{
    public Guid ChatSessionId { get; set; }

    public Guid? AgentId { get; set; }

    public ChatMessageRole Role { get; set; }

    public ChatMessageContentType ContentType { get; set; }

    public string Content { get; set; } = null!;

    public string? FileName { get; set; }

    public DateTime? DeliveredAt { get; set; }

    public ChatSession ChatSession { get; set; } = null!;

    public ChatSessionMessage()
    {
    }

    public ChatSessionMessage(Guid id) : base(id)
    {
    }
}