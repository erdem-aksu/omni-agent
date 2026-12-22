using System;

namespace OmniAgent.Agents;

public class CreateAgentTaskDto
{
    public Guid OwnerUserId { get; set; }

    public Guid FromAgentId { get; set; }

    public Guid ToAgentId { get; set; }

    public Guid? ChatSessionId { get; set; }

    public Guid? ParentTaskId { get; set; }

    public Guid CorrelationId { get; set; }

    public string EventName { get; set; } = "AgentTaskReceived";

    public string TaskText { get; set; } = null!;

    public string? ContextJson { get; set; }
}