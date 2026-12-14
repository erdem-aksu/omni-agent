using System;
using System.Collections.Generic;
using Volo.Abp.Localization;

namespace OmniAgent.Agents;

public class AgentModelProviderDefinition
{
    public string Id { get; set; } = string.Empty;

    public Guid? EntityId { get; set; }

    public ILocalizableString DisplayName { get; set; } = null!;

    public ILocalizableString? Description { get; set; }

    public AgentModelModality Modalities { get; set; }

    public string? DefaultEndpoint { get; set; }

    public string? ModelsEndpoint { get; set; }

    public string? ProtocolKind { get; set; }

    public bool IsEnabled { get; set; } = true;

    public bool IsDbDefined { get; set; }

    public bool SupportsFunctionCalling { get; set; } = true;

    public bool SupportsStreaming { get; set; } = true;

    public int ContextLength { get; set; }

    public List<AgentModelProviderFieldDefinition> Fields { get; set; } = [];
}