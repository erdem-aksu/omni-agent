using System.Collections.Generic;

namespace OmniAgent.Agents.Plugins;

public interface IAgentTextTemplatePlugin : IAgentPlugin
{
    string RenderTemplate(string template, Dictionary<string, object?>? data = null);
}