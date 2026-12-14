using System;
using System.Collections.Generic;

namespace OmniAgent.Agents;

public class ManagedAgentSummaryDto
{
    public Guid Id { get; set; }

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public AgentStatus Status { get; set; }

    public string? Version { get; set; }

    public string? ModelProviderType { get; set; }

    public string? Model { get; set; }

    public bool WebChatEnabled { get; set; }

    public List<string> EnabledPlugins { get; set; } = [];

    public int AutomationsTotal { get; set; }

    public int AutomationsActive { get; set; }

    public string? RunningAutomationName { get; set; }

    public bool? IsOnline { get; set; }

    public AgentActivityState? ActivityState { get; set; }

    public string? ActivityTitle { get; set; }

    public string? ActivityDetail { get; set; }

    public DateTime? ActivitySinceUtc { get; set; }

    public string? LastLogMessage { get; set; }

    public DateTime? LastLogTimeUtc { get; set; }
}