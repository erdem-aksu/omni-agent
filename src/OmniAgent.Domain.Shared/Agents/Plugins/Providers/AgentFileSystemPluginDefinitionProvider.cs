using System.Collections.Generic;

namespace OmniAgent.Agents.Plugins.Providers;

public class AgentFileSystemPluginDefinitionProvider : AgentPluginDefinitionProviderBase
{
    public override void Define(IAgentPluginDefinitionContext context)
    {
        context.Add(
            new AgentPluginDefinition
            {
                Name = "FileSystem",
                DisplayName = LS("Plugin.FileSystem"),
                Description = LS("Plugin.FileSystemDescription"),
                Icon = "folder",
                DisplayOrder = 38,
                RequiresHostAccess = true,
                PluginType = typeof(IAgentFileSystemPlugin),
                FieldDefinitions =
                [
                    new AgentPluginFieldDefinition
                    {
                        Name = "AllowedRoots",
                        DisplayName = LS("Plugin.FileSystem.AllowedRoots"),
                        ValueType = typeof(List<string>),
                        IsRequired = true,
                        DefaultValue = new List<string>(),
                        Description = LS("Plugin.FileSystem.AllowedRootsDescription")
                    },
                    new AgentPluginFieldDefinition
                    {
                        Name = "AllowDelete",
                        DisplayName = LS("Plugin.FileSystem.AllowDelete"),
                        ValueType = typeof(bool),
                        DefaultValue = false,
                        Description = LS("Plugin.FileSystem.AllowDeleteDescription")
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
                        DisplayName = LS("Plugin.FileSystem.ListDirectory"),
                        Description = LS("Plugin.FileSystem.ListDirectoryDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.FileSystem.ReadTextFile"),
                        Description = LS("Plugin.FileSystem.ReadTextFileDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.FileSystem.WriteTextFile"),
                        Description = LS("Plugin.FileSystem.WriteTextFileDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.FileSystem.CreateDirectory"),
                        Description = LS("Plugin.FileSystem.CreateDirectoryDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.FileSystem.Move"),
                        Description = LS("Plugin.FileSystem.MoveDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.FileSystem.Delete"),
                        Description = LS("Plugin.FileSystem.DeleteDescription")
                    }
                ]
            }
        );
    }
}