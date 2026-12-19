using System.Linq;
using FluentValidation;
using OmniAgent.Validation;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

public class AgentUpsertDtoValidator : FluentValidatorBase<AgentUpsertDto>
{
    public AgentUpsertDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        RuleFor(t => t.Name).NotEmpty().WithName(L["AgentName"]);
        RuleFor(t => t.ModelConfig).NotEmpty().WithName(L["ModelConfig"]).SetValidator(new AgentModelConfigUpsertDtoValidator(LazyServiceProvider));

        RuleFor(t => t.ResourceLimits.MemoryLimit).GreaterThan(0).When(t => t.ResourceLimits.MemoryLimit.HasValue).WithName(L["MemoryLimit"]);
        RuleFor(t => t.ResourceLimits.CpuQuota).GreaterThan(0).LessThanOrEqualTo(1000000).When(t => t.ResourceLimits.CpuQuota.HasValue).WithName(L["CpuQuota"]);
        RuleFor(t => t.ResourceLimits.CpuShares).GreaterThan(0).When(t => t.ResourceLimits.CpuShares.HasValue).WithName(L["CpuShares"]);
        RuleFor(t => t.ResourceLimits.BlkioWeight).InclusiveBetween((ushort) 10, (ushort) 1000).When(t => t.ResourceLimits.BlkioWeight.HasValue).WithName(L["BlkioWeight"]);

        RuleFor(t => t.McpServers)
            .Must(x => x.DistinctBy(t => t.Name).Count() == x.Count)
            .WithMessage(L["Validation:MustBeUnique", L["McpServers"]])
            .WithName(L["McpServers"])
            .ForEach(x => x.SetValidator(new AgentMcpServerUpsertDtoValidator(LazyServiceProvider)));

        RuleFor(t => t.SkillIds)
            .Must(x => x is not { Count: > AgentSkillLimits.MaxSkillsPerAgent })
            .WithMessage(L["Validation:ListCountExceedsLimit", AgentSkillLimits.MaxSkillsPerAgent])
            .WithName(L["Skills"]);

        RuleFor(t => t.Plugins)
            .Must(x => x.DistinctBy(t => t.PluginName).Count() == x.Count)
            .WithMessage(L["Validation:MustBeUnique", L["Plugins"]])
            .WithName(L["Plugins"])
            .ForEach(x => x.SetValidator(new AgentPluginUpsertDtoValidator(LazyServiceProvider)));

        RuleFor(t => t.ToolPolicies)
            .Must(m => m is not { Count: > 100 })
            .WithMessage(L["Validation:ListCountExceedsLimit", 100])
            .WithName(L["ToolPolicies"])
            .ForEach(x => x.SetValidator(new AgentToolPolicyRuleValidator(LazyServiceProvider)));

        RuleFor(t => t.Automations)
            .Must(x => x.DistinctBy(g => g.Name).Count() == x.Count)
            .WithMessage(L["Validation:MustBeUnique", L["Automations"]])
            .Must(m => m is not { Count: > 100 })
            .WithMessage(L["Validation:ListCountExceedsLimit", 100])
            .WithName(L["Automations"])
            .ForEach(x => x.SetValidator(new AutomationUpsertDtoValidator(LazyServiceProvider)));
    }
}