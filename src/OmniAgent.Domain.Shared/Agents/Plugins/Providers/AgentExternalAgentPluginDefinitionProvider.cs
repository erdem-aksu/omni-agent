using System.Collections.Generic;
using System.Linq;
using Volo.Abp;

namespace OmniAgent.Agents.Plugins.Providers;

public class AgentExternalAgentPluginDefinitionProvider : AgentPluginDefinitionProviderBase
{
    public override void Define(IAgentPluginDefinitionContext context)
    {
        context.Add(
            new AgentPluginDefinition
            {
                Name = "ExternalAgent",
                DisplayName = LS("Plugin.ExternalAgent"),
                Description = LS("Plugin.ExternalAgentDescription"),
                Icon = "smart_toy",
                DisplayOrder = 41,
                RequiresHostAccess = true,
                PluginType = typeof(IAgentExternalAgentPlugin),
                FieldDefinitions =
                [
                    new AgentPluginFieldDefinition
                    {
                        Name = "ProfileId",
                        DisplayName = LS("Plugin.ExternalAgent.ProfileId"),
                        ValueType = typeof(string),
                        DefaultValue = "custom",
                        Description = LS("Plugin.ExternalAgent.ProfileIdDescription"),
                        SelectItems = ExternalAgentProfile.All.Select(x => new NameValue(x.DisplayName, x.Id)).ToList()
                    },
                    new AgentPluginFieldDefinition
                    {
                        Name = "Command",
                        DisplayName = LS("Plugin.ExternalAgent.Command"),
                        ValueType = typeof(string),
                        Description = LS("Plugin.ExternalAgent.CommandDescription")
                    },
                    new AgentPluginFieldDefinition
                    {
                        Name = "Arguments",
                        DisplayName = LS("Plugin.ExternalAgent.Arguments"),
                        ValueType = typeof(string),
                        DefaultValue = "",
                        Description = LS("Plugin.ExternalAgent.ArgumentsDescription")
                    },
                    new AgentPluginFieldDefinition
                    {
                        Name = "PromptViaStdin",
                        DisplayName = LS("Plugin.ExternalAgent.PromptViaStdin"),
                        ValueType = typeof(bool),
                        DefaultValue = false,
                        Description = LS("Plugin.ExternalAgent.PromptViaStdinDescription")
                    },
                    new AgentPluginFieldDefinition
                    {
                        Name = "AllowedRoots",
                        DisplayName = LS("Plugin.FileSystem.AllowedRoots"),
                        ValueType = typeof(List<string>),
                        DefaultValue = new List<string>(),
                        Description = LS("Plugin.ExternalAgent.AllowedRootsDescription")
                    },
                    new AgentPluginFieldDefinition
                    {
                        Name = "TimeoutSeconds",
                        DisplayName = LS("Plugin.Process.TimeoutSeconds"),
                        ValueType = typeof(int),
                        DefaultValue = 600,
                        Description = LS("Plugin.ExternalAgent.TimeoutSecondsDescription")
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
                    },
                    new AgentPluginFieldDefinition
                    {
                        Name = "ContinuationArguments",
                        DisplayName = LS("Plugin.ExternalAgent.ContinuationArguments"),
                        ValueType = typeof(string),
                        DefaultValue = "",
                        Description = LS("Plugin.ExternalAgent.ContinuationArgumentsDescription")
                    },
                    new AgentPluginFieldDefinition
                    {
                        Name = "SessionIdCapturePattern",
                        DisplayName = LS("Plugin.ExternalAgent.SessionIdCapturePattern"),
                        ValueType = typeof(string),
                        DefaultValue = "",
                        Description = LS("Plugin.ExternalAgent.SessionIdCapturePatternDescription")
                    },
                    new AgentPluginFieldDefinition
                    {
                        Name = "StreamOutput",
                        DisplayName = LS("Plugin.ExternalAgent.StreamOutput"),
                        ValueType = typeof(bool),
                        DefaultValue = true,
                        Description = LS("Plugin.ExternalAgent.StreamOutputDescription")
                    }
                ],
                ToolDefinitions =
                [
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.ExternalAgent.RunExternalAgent"),
                        Description = LS("Plugin.ExternalAgent.RunExternalAgentDescription")
                    }
                ]
            }
        );
    }
}