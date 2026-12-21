using System.Collections.Generic;
using System.Linq;
using FluentValidation;
using OmniAgent.Localization;
using OmniAgent.Nodes;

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
                SupportedNodeKinds = [NodeKind.LocalWorker],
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
                        Name = "WatchPaths",
                        DisplayName = LS("Plugin.FileSystem.WatchPaths"),
                        ValueType = typeof(List<string>),
                        DefaultValue = new List<string>(),
                        Description = LS("Plugin.FileSystem.WatchPathsDescription")
                    }.SetValidation<List<string>>(
                        (_, rule, l) => rule
                            .Must(paths => paths == null || paths.All(path => !string.IsNullOrWhiteSpace(path) && path.Length <= 1024))
                            .WithMessage(LS("Validation:InvalidValue").Localize(l, LS("Plugin.FileSystem.WatchPaths").Localize(l)))
                    ),
                    new AgentPluginFieldDefinition
                    {
                        Name = "WatchIncludeSubdirectories",
                        DisplayName = LS("Plugin.FileSystem.WatchIncludeSubdirectories"),
                        ValueType = typeof(bool),
                        DefaultValue = false,
                        Description = LS("Plugin.FileSystem.WatchIncludeSubdirectoriesDescription")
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
                EventDefinitions =
                [
                    new AgentPluginEventDefinition
                    {
                        Name = "FileChanged",
                        DisplayName = LS("Plugin.FileSystem.FileChanged"),
                        Description = LS("Plugin.FileSystem.FileChangedDescription"),
                        EventDataFields =
                        [
                            "EventData.ChangedFilePath",
                            "EventData.ChangeType",
                            "EventData.WatchPath"
                        ]
                    }
                ]
            }
        );
    }
}