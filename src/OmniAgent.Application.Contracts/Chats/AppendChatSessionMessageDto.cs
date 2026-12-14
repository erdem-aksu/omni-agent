using System;

namespace OmniAgent.Chats;

public class AppendChatSessionMessageDto
{
    public Guid ChatSessionId { get; set; }

    public Guid? AgentId { get; set; }

    public ChatMessageRole Role { get; set; }

    public ChatMessageContentType ContentType { get; set; } = ChatMessageContentType.Text;

    public string Content { get; set; } = string.Empty;

    public string? FileName { get; set; }
}