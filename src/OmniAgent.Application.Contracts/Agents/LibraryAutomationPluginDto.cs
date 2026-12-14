using System.Collections.Generic;

namespace OmniAgent.Agents;

public class LibraryAutomationPluginDto
{
    public string PluginName { get; set; } = null!;

    public bool IsEnabledByDefault { get; set; } = true;

    public bool IsRequired { get; set; }

    public Dictionary<string, object?> DefaultConfiguration { get; set; } = new();
}