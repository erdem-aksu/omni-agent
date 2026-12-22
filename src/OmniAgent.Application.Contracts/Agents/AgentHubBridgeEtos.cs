using System;
using System.Collections.Generic;

namespace OmniAgent.Agents;

public enum AgentChatEventType
{
    ChatResponse,
    ChatStreamChunk,
    ChatStreamEnd,
    ImageResponse,
    TypingIndicator,
    ImageGenerationStatus,
    ToolActivity,
    PendingAction,
    AgentOffline
}

/// <summary>
/// Carries an output of an agent connection to the user interface host.
/// </summary>
public class AgentChatEventEto
{
    public AgentChatEventType Type { get; set; }

    public Guid AgentId { get; set; }

    public string SessionId { get; set; } = string.Empty;

    public string? Content { get; set; }

    /// <summary>
    /// The position of a chat stream event in its stream, so a reordered or redelivered event can be dropped.
    /// Zero when the event does not belong to a stream.
    /// </summary>
    public long Sequence { get; set; }
}

public enum AgentChatCommandType
{
    SendSessionMessage,
    SendDirectMessage,
    CancelMessage,
    ClearSession
}

/// <summary>
/// Asks the host that owns the agent connections to act on behalf of the user interface.
/// </summary>
public class AgentChatCommandEto
{
    public AgentChatCommandType Type { get; set; }

    public Guid AgentId { get; set; }

    public Guid SessionId { get; set; }

    public string? Message { get; set; }

    /// <summary>
    /// The history ends before this message. Null means it holds every message of the session.
    /// </summary>
    public Guid? HistoryBeforeMessageId { get; set; }

    public List<AgentChatAttachmentEto> Attachments { get; set; } = [];
}

public class AgentChatAttachmentEto
{
    public Guid MessageId { get; set; }

    public string FileName { get; set; } = string.Empty;

    public string ContentType { get; set; } = string.Empty;
}

public class AgentPresenceEto
{
    public Guid AgentId { get; set; }

    public Guid? UserId { get; set; }

    public bool IsConnected { get; set; }
}

public class AgentActivityChangedEto
{
    public AgentActivityDto Activity { get; set; } = null!;
}

/// <summary>
/// Asks the agent host to run a stdio MCP test on the agent's machine; the answer comes back as <see cref="AgentMcpStdioTestResponseEto"/>.
/// </summary>
public class AgentMcpStdioTestRequestEto
{
    public Guid RequestId { get; set; }

    public Guid AgentId { get; set; }

    public McpStdioTestDto Input { get; set; } = null!;
}

public class AgentMcpStdioTestResponseEto
{
    public Guid RequestId { get; set; }

    public McpServerTestResultDto? Result { get; set; }
}