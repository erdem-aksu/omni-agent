using System.ComponentModel.DataAnnotations.Schema;
using OmniAgent.Agents.Plugins;

namespace OmniAgent.Agents;

public class LibraryAutomationPlugin
{
    public string PluginName { get; set; } = null!;

    [NotMapped]
    public AgentPluginConfigurationDictionary Configuration { get; set; } = new();
}