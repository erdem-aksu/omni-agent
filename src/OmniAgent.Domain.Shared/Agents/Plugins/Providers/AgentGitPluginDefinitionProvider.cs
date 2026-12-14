using System.Collections.Generic;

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
                ],
                ToolDefinitions =
                [
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Git.GitStatus"),
                        Description = LS("Plugin.Git.GitStatusDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Git.GitDiff"),
                        Description = LS("Plugin.Git.GitDiffDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Git.GitLog"),
                        Description = LS("Plugin.Git.GitLogDescription")
                    }
                ]
            }
        );
    }
}