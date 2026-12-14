using System.Linq;
using FluentValidation;
using OmniAgent.Localization;
using Volo.Abp;

namespace OmniAgent.Agents.Plugins.Providers;

public class AgentWebExtractPluginDefinitionProvider : AgentPluginDefinitionProviderBase
{
    public override void Define(IAgentPluginDefinitionContext context)
    {
        context.Add(
            new AgentPluginDefinition
            {
                Name = "WebExtract",
                DisplayName = LS("Plugin.WebExtract"),
                Description = LS("Plugin.WebExtractDescription"),
                Icon = "download",
                DisplayOrder = 33,
                PluginType = typeof(IAgentWebExtractPlugin),
                FieldDefinitions =
                [
                    new AgentPluginFieldDefinition
                    {
                        Name = "ExtractProvider",
                        DisplayName = LS("ExtractProvider"),
                        ValueType = typeof(string),
                        IsRequired = true,
                        DefaultValue = "tavily",
                        SelectItems =
                        [
                            new NameValue("Tavily", "tavily")
                        ]
                    }.SetValidation<string>(
                        (_, rule, l) => rule.Must(value => new[] { "tavily" }.Contains(value))
                            .WithMessage(LS("Validation:InvalidValue").Localize(l, LS("ExtractProvider").Localize(l)))
                    ),

                    new AgentPluginFieldDefinition
                    {
                        Name = "ApiKey",
                        DisplayName = LS("ApiKey"),
                        ValueType = typeof(string),
                        IsRequired = true,
                        IsEncrypted = true,
                        Description = LS("Plugin.WebExtract.ApiKeyDescription")
                    },

                    new AgentPluginFieldDefinition
                    {
                        Name = "MaxLength",
                        DisplayName = LS("MaxLength"),
                        ValueType = typeof(int),
                        IsRequired = false,
                        DefaultValue = 10000,
                        Description = LS("Plugin.WebExtract.MaxLengthDescription")
                    }.SetValidation<int>(
                        (_, rule, _) => rule.InclusiveBetween(1000, 50000)
                    )
                ],
                ToolDefinitions =
                [
                    new AgentPluginToolDefinition
                    {
                        DisplayName = LS("Plugin.WebExtract.ExtractContent"),
                        Description = LS("Plugin.WebExtract.ExtractContentDescription")
                    }
                ]
            }
        );
    }
}