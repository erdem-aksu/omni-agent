using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using FluentValidation;
using OmniAgent.Agents.ToolPolicies;
using OmniAgent.Validation;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

public class AgentToolPolicyRuleValidator : FluentValidatorBase<AgentToolPolicyRule>
{
    public AgentToolPolicyRuleValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        RuleFor(t => t.Name).MaximumLength(100).WithName(L["ToolPolicyName"]);
        RuleFor(t => t.PluginName).NotEmpty().MaximumLength(100).WithName(L["ToolPolicyPlugin"]);
        RuleFor(t => t.FunctionName).NotEmpty().MaximumLength(100).WithName(L["ToolPolicyFunction"]);
        RuleFor(t => t.Effect).IsInEnum().WithName(L["ToolPolicyEffect"]);

        When(
            t => t.Condition != null,
            () =>
            {
                RuleFor(t => t.Condition!.ArgumentName).NotEmpty().MaximumLength(100).WithName(L["ToolPolicyArgumentName"]);
                RuleFor(t => t.Condition!.Operator).IsInEnum().WithName(L["ToolPolicyOperator"]);
                RuleFor(t => t.Condition!.Value).NotEmpty().MaximumLength(500).WithName(L["ToolPolicyValue"]);
                RuleFor(t => t.Condition!.Value)
                    .Must(IsValidRegex)
                    .When(t => t.Condition!.Operator == ToolPolicyOperator.Matches && !string.IsNullOrEmpty(t.Condition.Value))
                    .WithMessage(L["ToolPolicyInvalidRegex"])
                    .WithName(L["ToolPolicyValue"]);
                RuleFor(t => t.Condition!.Value)
                    .Must(x => decimal.TryParse(x, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
                    .When(t => t.Condition!.Operator >= ToolPolicyOperator.GreaterThan && !string.IsNullOrEmpty(t.Condition.Value))
                    .WithMessage(L["ToolPolicyInvalidNumber"])
                    .WithName(L["ToolPolicyValue"]);
            }
        );

        When(
            t => t.RunUsage != null,
            () =>
            {
                RuleFor(t => t.RunUsage!.MinToolCalls).GreaterThan(0).When(t => t.RunUsage!.MinToolCalls != null).WithName(L["ToolPolicyMinToolCalls"]);
                RuleFor(t => t.RunUsage!.MinTokens).GreaterThan(0).When(t => t.RunUsage!.MinTokens != null).WithName(L["ToolPolicyMinTokens"]);
                RuleFor(t => t.RunUsage!)
                    .Must(x => x.MinToolCalls != null || x.MinTokens != null)
                    .WithMessage(L["ToolPolicyRunUsageRequired"])
                    .WithName(L["ToolPolicyRunUsage"]);
            }
        );

        When(
            t => t.TimeWindow != null,
            () =>
            {
                RuleFor(t => t.TimeWindow!.Days)
                    .Must(x => x.All(Enum.IsDefined) && x.Distinct().Count() == x.Count)
                    .WithName(L["ToolPolicyDays"]);
                RuleFor(t => t.TimeWindow!.StartTime)
                    .Must(x => x is null || (x >= TimeSpan.Zero && x < TimeSpan.FromDays(1)))
                    .WithName(L["ToolPolicyStartTime"]);
                RuleFor(t => t.TimeWindow!.EndTime)
                    .Must(x => x is null || (x >= TimeSpan.Zero && x <= TimeSpan.FromDays(1)))
                    .WithName(L["ToolPolicyEndTime"]);
                RuleFor(t => t.TimeWindow!.TimeZoneId)
                    .Must(IsKnownTimeZone)
                    .When(t => !string.IsNullOrWhiteSpace(t.TimeWindow!.TimeZoneId))
                    .WithMessage(L["ToolPolicyInvalidTimeZone"])
                    .WithName(L["ToolPolicyTimeZone"]);
            }
        );
    }

    private static bool IsValidRegex(string? pattern)
    {
        try
        {
            _ = new Regex(pattern!, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(250));
            return true;
        }
        catch (ArgumentException)
        {
            // ignore
            return false;
        }
    }

    private static bool IsKnownTimeZone(string? timeZoneId)
    {
        try
        {
            TimeZoneInfo.FindSystemTimeZoneById(timeZoneId!);
            return true;
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            // ignore
            return false;
        }
    }
}