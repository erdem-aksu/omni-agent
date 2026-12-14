using System.Linq;
using FluentValidation;
using OmniAgent.Validation;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

public class AutomationGenerateStepsDtoValidator : FluentValidatorBase<AutomationGenerateStepsDto>
{
    public AutomationGenerateStepsDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        RuleFor(t => t.Name).NotEmpty().WithName(L["AgentName"]);

        RuleFor(t => t.ModelConfig).NotEmpty().WithName(L["ModelConfig"]).SetValidator(new AgentModelConfigUpsertDtoValidator(LazyServiceProvider));

        RuleFor(t => t.McpServers)
            .Must(x => x.DistinctBy(t => t.Name).Count() == x.Count)
            .WithMessage(L["Validation:MustBeUnique", L["McpServers"]])
            .WithName(L["McpServers"])
            .ForEach(x => x.SetValidator(new AgentMcpServerUpsertDtoValidator(LazyServiceProvider)));

        RuleFor(t => t.Plugins)
            .Must(x => x.DistinctBy(t => t.PluginName).Count() == x.Count)
            .WithMessage(L["Validation:MustBeUnique", L["Plugins"]])
            .WithName(L["Plugins"])
            .ForEach(x => x.SetValidator(new AgentPluginUpsertDtoValidator(LazyServiceProvider)));
    }
}