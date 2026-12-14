using System;
using Volo.Abp.Application.Dtos;

namespace OmniAgent.Chats;

public class PendingChatUserMessageDto : EntityDto<Guid>
{
    public Guid ChatSessionId { get; set; }

    public Guid? AgentId { get; set; }

    public ChatMessageContentType ContentType { get; set; }

    public string Content { get; set; } = string.Empty;

    public string? FileName { get; set; }

    public DateTime CreationTime { get; set; }
}