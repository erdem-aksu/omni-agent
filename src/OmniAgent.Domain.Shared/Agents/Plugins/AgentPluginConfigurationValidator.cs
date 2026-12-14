using OmniAgent.Validation;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents.Plugins;

public class AgentPluginConfigurationValidator : FluentValidatorBase<AgentPluginConfigurationDictionary>
{
    public bool IsEnabled { get; }

    public bool IsNew { get; }

    public AgentPluginDefinition PluginDefinition { get; }

    public AgentPluginConfigurationValidator(
        IAbpLazyServiceProvider lazyServiceProvider,
        AgentPluginDefinition pluginDefinition,
        bool isEnabled,
        bool isNew) : base(lazyServiceProvider)
    {
        IsNew = isNew;
        IsEnabled = isEnabled;
        PluginDefinition = pluginDefinition;

        foreach (var fieldDefinition in pluginDefinition.FieldDefinitions)
        {
            fieldDefinition.GetValidation().Invoke(this, StringLocalizerFactory);
        }
    }
}