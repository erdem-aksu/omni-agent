using System;
using FluentValidation;
using OmniAgent.Localization;
using Volo.Abp;

namespace OmniAgent.Agents.Plugins.Providers;

public class AgentWebSearchPluginDefinitionProvider : AgentPluginDefinitionProviderBase
{
    public override void Define(IAgentPluginDefinitionContext context)
    {
        context.Add(
            new AgentPluginDefinition
            {
                Name = "WebSearch",
                DisplayName = LS("Plugin.WebSearch"),
                Description = LS("Plugin.WebSearchDescription"),
                Icon = "search",
                DisplayOrder = 32,
                PluginType = typeof(IAgentWebSearchPlugin),
                FieldDefinitions =
                [
                    new AgentPluginFieldDefinition
                    {
                        Name = "SearchProvider",
                        DisplayName = LS("SearchProvider"),
                        ValueType = typeof(string),
                        IsRequired = true,
                        DefaultValue = "google",
                        SelectItems =
                        [
                            new NameValue("Google", "google"),
                            new NameValue("Bing", "bing"),
                            new NameValue("Brave", "brave"),
                            new NameValue("Tavily", "tavily")
                        ]
                    }.SetValidation<string>(
                        (_, rule, l) => rule.Must(value => new[] { "google", "bing", "brave", "tavily" }.Contains(value))
                            .WithMessage(LS("Validation:InvalidValue").Localize(l, LS("SearchProvider").Localize(l)))
                    ),

                    new AgentPluginFieldDefinition
                    {
                        Name = "ApiKey",
                        DisplayName = LS("ApiKey"),
                        ValueType = typeof(string),
                        IsRequired = true,
                        IsEncrypted = true,
                        Description = LS("Plugin.WebSearch.ApiKeyDescription")
                    },

                    new AgentPluginFieldDefinition
                    {
                        Name = "SearchEngineId",
                        DisplayName = LS("SearchEngineId"),
                        ValueType = typeof(string),
                        IsRequired = false,
                        Description = LS("Plugin.WebSearch.SearchEngineIdDescription")
                    }.SetValidation<string>(
                        (v, rule, _) => rule.If(v.IsEnabled, r => r.NotEmpty().When(c => c.GetValueOrDefaultAs<string>("SearchProvider") == "google"))
                    ),

                    new AgentPluginFieldDefinition
                    {
                        Name = "Count",
                        DisplayName = LS("ResultCount"),
                        ValueType = typeof(int),
                        IsRequired = false,
                        DefaultValue = 5,
                        Description = LS("Plugin.WebSearch.CountDescription")
                    }.SetValidation<int>(
                        (_, rule, _) => rule.InclusiveBetween(1, 20)
                    )
                ],
                ToolDefinitions =
                [
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.WebSearch.SearchWeb"),
                        Description = LS("Plugin.WebSearch.SearchWebDescription")
                    }
                ]
            }
        );
    }
}