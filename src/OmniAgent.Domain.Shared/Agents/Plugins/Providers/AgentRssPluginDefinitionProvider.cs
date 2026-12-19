using FluentValidation;

namespace OmniAgent.Agents.Plugins.Providers;

public class AgentRssPluginDefinitionProvider : AgentPluginDefinitionProviderBase
{
    public override void Define(IAgentPluginDefinitionContext context)
    {
        context.Add(
            new AgentPluginDefinition
            {
                Name = "Rss",
                DisplayName = LS("Plugin.Rss"),
                Description = LS("Plugin.RssDescription"),
                Icon = "rss_feed",
                DisplayOrder = 43,
                PluginType = typeof(IAgentRssPlugin),
                FieldDefinitions =
                [
                    new AgentPluginFieldDefinition
                    {
                        Name = "MaxItems",
                        DisplayName = LS("Plugin.Rss.MaxItems"),
                        ValueType = typeof(int),
                        DefaultValue = 20,
                        Description = LS("Plugin.Rss.MaxItemsDescription")
                    }.SetValidation<int>(
                        (_, rule, _) => rule.InclusiveBetween(1, 100)
                    ),

                    new AgentPluginFieldDefinition
                    {
                        Name = "MaxSummaryLength",
                        DisplayName = LS("Plugin.Rss.MaxSummaryLength"),
                        ValueType = typeof(int),
                        DefaultValue = 500,
                        Description = LS("Plugin.Rss.MaxSummaryLengthDescription")
                    }.SetValidation<int>(
                        (_, rule, _) => rule.InclusiveBetween(100, 5000)
                    )
                ]
            }
        );
    }
}