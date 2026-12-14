using System.Collections.Generic;

namespace OmniAgent.Agents.Plugins.Providers;

public class AgentProcessPluginDefinitionProvider : AgentPluginDefinitionProviderBase
{
    public override void Define(IAgentPluginDefinitionContext context)
    {
        context.Add(
            new AgentPluginDefinition
            {
                Name = "Process",
                DisplayName = LS("Plugin.Process"),
                Description = LS("Plugin.ProcessDescription"),
                Icon = "terminal",
                DisplayOrder = 39,
                RequiresHostAccess = true,
                PluginType = typeof(IAgentProcessPlugin),
                FieldDefinitions =
                [
                    new AgentPluginFieldDefinition
                    {
                        Name = "AllowedCommands",
                        DisplayName = LS("Plugin.Process.AllowedCommands"),
                        ValueType = typeof(List<string>),
                        IsRequired = true,
                        DefaultValue = new List<string>(),
                        Description = LS("Plugin.Process.AllowedCommandsDescription")
                    },
                    new AgentPluginFieldDefinition
                    {
                        Name = "AllowedRoots",
                        DisplayName = LS("Plugin.FileSystem.AllowedRoots"),
                        ValueType = typeof(List<string>),
                        DefaultValue = new List<string>(),
                        Description = LS("Plugin.Process.AllowedRootsDescription")
                    },
                    new AgentPluginFieldDefinition
                    {
                        Name = "TimeoutSeconds",
                        DisplayName = LS("Plugin.Process.TimeoutSeconds"),
                        ValueType = typeof(int),
                        DefaultValue = 120,
                        Description = LS("Plugin.Process.TimeoutSecondsDescription")
                    },
                    new AgentPluginFieldDefinition
                    {
                        Name = "RequireApproval",
                        DisplayName = LS("Plugin.Approval.RequireApproval"),
                        ValueType = typeof(bool),
                        DefaultValue = true,
                        Description = LS("Plugin.Approval.RequireApprovalDescription")
                    },
                    new AgentPluginFieldDefinition
                    {
                        Name = "ApprovalDirectory",
                        DisplayName = LS("Plugin.Approval.ApprovalDirectory"),
                        ValueType = typeof(string),
                        DefaultValue = "",
                        Description = LS("Plugin.Approval.ApprovalDirectoryDescription")
                    },
                    new AgentPluginFieldDefinition
                    {
                        Name = "ApprovalTimeoutSeconds",
                        DisplayName = LS("Plugin.Approval.ApprovalTimeoutSeconds"),
                        ValueType = typeof(int),
                        DefaultValue = 300,
                        Description = LS("Plugin.Approval.ApprovalTimeoutSecondsDescription")
                    }
                ],
                ToolDefinitions =
                [
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Process.RunProcess"),
                        Description = LS("Plugin.Process.RunProcessDescription")
                    }
                ]
            }
        );
    }
}