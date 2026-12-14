using System;
using System.Collections.Generic;

namespace OmniAgent.Agents;

public class AgentModelProviderDefinitionDto
{
    public string Id { get; set; } = string.Empty;

    public Guid? EntityId { get; set; }

    public string DisplayName { get; set; } = string.Empty;

    public string? Description { get; set; }

    public AgentModelModality Modalities { get; set; }

    public string? ProtocolKind { get; set; }

    public string? DefaultEndpoint { get; set; }

    public string? ModelsEndpoint { get; set; }

    public bool IsEnabled { get; set; } = true;

    public bool IsDbDefined { get; set; }

    public bool SupportsFunctionCalling { get; set; } = true;

    public bool SupportsStreaming { get; set; } = true;

    public int ContextLength { get; set; }

    public List<AgentModelProviderFieldDto> Fields { get; set; } = [];
}