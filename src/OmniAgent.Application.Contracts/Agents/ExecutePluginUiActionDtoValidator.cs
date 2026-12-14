using FluentValidation;
using OmniAgent.Agents.Plugins;
using OmniAgent.Validation;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

public class ExecutePluginUiActionDtoValidator : FluentValidatorBase<ExecutePluginUiActionDto>
{
    public ExecutePluginUiActionDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        var agentPluginManager = LazyServiceProvider.LazyGetRequiredService<AgentPluginManager>();

        ClassLevelCascadeMode = CascadeMode.Stop;

        RuleFor(t => t.PluginName)
            .NotEmpty()
            .WithName(L["PluginName"])
            .Must(x => agentPluginManager.GetPluginDefinition(x) != null)
            .WithMessage(L["Validation:PluginNotFound", L["PluginName"]]);

        RuleFor(t => t.ActionName)
            .NotEmpty()
            .WithName(L["ActionName"]);

        RuleFor(t => t.Configuration)
            .SetValidator(d => new AgentPluginConfigurationValidator(LazyServiceProvider, agentPluginManager.GetPluginDefinition(d.PluginName) ?? new AgentPluginDefinition(), true, false))
            .WithName(L["Configuration"]);
    }
}
