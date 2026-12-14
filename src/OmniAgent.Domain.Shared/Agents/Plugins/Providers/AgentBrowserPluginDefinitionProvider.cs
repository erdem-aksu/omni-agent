using System.Collections.Generic;

namespace OmniAgent.Agents.Plugins.Providers;

public class AgentBrowserPluginDefinitionProvider : AgentPluginDefinitionProviderBase
{
    public override void Define(IAgentPluginDefinitionContext context)
    {
        context.Add(
            new AgentPluginDefinition
            {
                Name = "Browser",
                DisplayName = LS("Plugin.Browser"),
                Description = LS("Plugin.BrowserDescription"),
                Icon = "language",
                DisplayOrder = 42,
                RequiresHostAccess = true,
                PluginType = typeof(IAgentBrowserPlugin),
                FieldDefinitions =
                [
                    new AgentPluginFieldDefinition
                    {
                        Name = "Headless",
                        DisplayName = LS("Plugin.Browser.Headless"),
                        ValueType = typeof(bool),
                        DefaultValue = true,
                        Description = LS("Plugin.Browser.HeadlessDescription")
                    },
                    new AgentPluginFieldDefinition
                    {
                        Name = "AllowedDomains",
                        DisplayName = LS("Plugin.Browser.AllowedDomains"),
                        ValueType = typeof(List<string>),
                        DefaultValue = new List<string>(),
                        Description = LS("Plugin.Browser.AllowedDomainsDescription")
                    },
                    new AgentPluginFieldDefinition
                    {
                        Name = "AllowedRoots",
                        DisplayName = LS("Plugin.FileSystem.AllowedRoots"),
                        ValueType = typeof(List<string>),
                        DefaultValue = new List<string>(),
                        Description = LS("Plugin.Browser.AllowedRootsDescription")
                    },
                    new AgentPluginFieldDefinition
                    {
                        Name = "ProfileDirectory",
                        DisplayName = LS("Plugin.Browser.ProfileDirectory"),
                        ValueType = typeof(string),
                        DefaultValue = "",
                        Description = LS("Plugin.Browser.ProfileDirectoryDescription")
                    }
                ],
                ToolDefinitions =
                [
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Browser.BrowserNavigate"),
                        Description = LS("Plugin.Browser.BrowserNavigateDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Browser.BrowserGetText"),
                        Description = LS("Plugin.Browser.BrowserGetTextDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Browser.BrowserClick"),
                        Description = LS("Plugin.Browser.BrowserClickDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Browser.BrowserFill"),
                        Description = LS("Plugin.Browser.BrowserFillDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Browser.BrowserScreenshot"),
                        Description = LS("Plugin.Browser.BrowserScreenshotDescription")
                    },
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.Browser.BrowserClose"),
                        Description = LS("Plugin.Browser.BrowserCloseDescription")
                    }
                ]
            }
        );
    }
}