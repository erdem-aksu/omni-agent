using System.Collections.Generic;
using OmniAgent.Agents.Plugins;
using Volo.Abp;
using Volo.Abp.DependencyInjection;
using Volo.Abp.ObjectMapping;

namespace OmniAgent.Agents;

public class LibraryAutomationFromAgentBuilder : ITransientDependency
{
    private readonly AgentPluginManager _agentPluginManager;
    private readonly IObjectMapper _objectMapper;

    public LibraryAutomationFromAgentBuilder(
        AgentPluginManager agentPluginManager,
        IObjectMapper objectMapper)
    {
        _agentPluginManager = agentPluginManager;
        _objectMapper = objectMapper;
    }

    public void BuildLibraryAutomationFromAgent(ILibraryAutomationData template, Agent agent, ICollection<Automation> automations)
    {
        template.ModelConfig = _objectMapper.Map<AgentModelConfig, LibraryAutomationModelConfig>(agent.ModelConfig);
        template.McpServers = _objectMapper.Map<ICollection<AgentMcpServer>, List<LibraryAutomationMcpServer>>(agent.McpServers);
        template.Automations = _objectMapper.Map<ICollection<Automation>, List<LibraryAutomationEntry>>(automations);
        template.Plugins = [];

        foreach (var plugin in agent.Plugins)
        {
            var definition = _agentPluginManager.GetPluginDefinition(plugin.PluginName)
                             ?? throw new AbpException($"Plugin definition '{plugin.PluginName}' was not found.");
            var templatePlugin = _objectMapper.Map<AgentPlugin, LibraryAutomationPlugin>(plugin);
            templatePlugin.Configuration = _agentPluginManager.MapConfiguration(
                plugin.Configuration,
                templatePlugin.Configuration,
                definition.FieldDefinitions
            );
            template.Plugins.Add(templatePlugin);
        }

        template.AgentBio = agent.Description;
    }
}