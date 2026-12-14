using System;
using Volo.Abp.Domain.Entities.Auditing;

namespace OmniAgent.Chats;

public class ChatPendingAction : FullAuditedAggregateRoot<Guid>
{
    public Guid ChatSessionId { get; set; }

    public Guid RequestedByAgentId { get; set; }

    public Guid OwnerUserId { get; set; }

    public string ActionType { get; set; } = null!;

    public string Title { get; set; } = null!;

    public string ParametersJson { get; set; } = "{}";

    public ChatPendingActionStatus Status { get; set; } = ChatPendingActionStatus.Pending;

    public string? ResultMessage { get; set; }

    public string? ErrorMessage { get; set; }

    public DateTime ExpiresAtUtc { get; set; }

    public DateTime? ExecutedAtUtc { get; set; }

    public ChatPendingAction()
    {
    }

    public ChatPendingAction(Guid id) : base(id)
    {
    }
}