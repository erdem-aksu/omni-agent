using System;
using System.Collections.Generic;
using OmniAgent.Nodes;
using Volo.Abp;
using Volo.Abp.Localization;

namespace OmniAgent.Agents.Plugins;

public class AgentPluginDefinition
{
    public string Name { get; init; } = null!;

    public ILocalizableString DisplayName { get; init; } = null!;

    public ILocalizableString? Description { get; init; }

    public string Icon { get; init; } = null!;

    public int DisplayOrder { get; init; } = 1000;

    public bool RequiresHostAccess { get; init; }

    /// <summary>
    /// The plugin can reach the owner's other agents or run management actions in the owner's name.
    /// </summary>
    public bool ReachesOtherAgents { get; init; }

    /// <summary>
    /// Node kinds the plugin can run on. Empty means every node kind.
    /// </summary>
    public List<NodeKind> SupportedNodeKinds { get; init; } = [];

    public List<AgentPluginFieldDefinition> FieldDefinitions { get; init; } = [];

    public List<AgentPluginUiActionDefinition> UiActionDefinitions { get; init; } = [];

    public List<AgentPluginEventDefinition> EventDefinitions { get; init; } = [];

    public List<string> ApprovalChannelFields { get; init; } = [];

    public Type PluginType
    {
        get;
        init => field = Check.AssignableTo<IAgentPlugin>(value, nameof(PluginType));
    } = null!;

    public bool SupportsNodeKind(NodeKind nodeKind) => SupportedNodeKinds.Count == 0 || SupportedNodeKinds.Contains(nodeKind);
}