using System.Collections.Generic;
using OmniAgent.Nodes;

namespace OmniAgent.Agents.Plugins.Providers;

public class AgentGitPluginDefinitionProvider : AgentPluginDefinitionProviderBase
{
    public override void Define(IAgentPluginDefinitionContext context)
    {
        context.Add(
            new AgentPluginDefinition
            {
                Name = "Git",
                DisplayName = LS("Plugin.Git"),
                Description = LS("Plugin.GitDescription"),
                Icon = "source",
                DisplayOrder = 40,
                RequiresHostAccess = true,
                SupportedNodeKinds = [NodeKind.LocalWorker],
                PluginType = typeof(IAgentGitPlugin),
                FieldDefinitions =
                [
                    new AgentPluginFieldDefinition
                    {
                        Name = "AllowedRoots",
                        DisplayName = LS("Plugin.FileSystem.AllowedRoots"),
                        ValueType = typeof(List<string>),
                        IsRequired = true,
                        DefaultValue = new List<string>(),
                        Description = LS("Plugin.Git.AllowedRootsDescription")
                    }
                ]
            }
        );
    }
}