using System;
using System.Threading.Tasks;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.Agents.ToolPolicies;
using Shouldly;
using Xunit;

namespace OmniAgent.Agents;

public class AgentToolPolicyRuleValidatorTests : OmniAgentApplicationTestBase<OmniAgentApplicationTestModule>
{
    private IValidator<AgentToolPolicyRule> Validator =>
        ServiceProvider.GetRequiredService<IValidator<AgentToolPolicyRule>>();

    [Fact]
    public async Task Valid_rule_should_pass()
    {
        var rule = new AgentToolPolicyRule
        {
            Name = "Block deletes",
            PluginName = "FileSystem",
            FunctionName = "Delete*",
            Effect = ToolPolicyEffect.Deny
        };

        (await Validator.ValidateAsync(rule)).IsValid.ShouldBeTrue();
    }

    [Fact]
    public async Task Empty_plugin_or_function_should_fail()
    {
        var result = await Validator.ValidateAsync(
            new AgentToolPolicyRule
            {
                PluginName = "",
                FunctionName = "",
                Effect = ToolPolicyEffect.Allow
            }
        );

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(x => x.PropertyName == nameof(AgentToolPolicyRule.PluginName));
        result.Errors.ShouldContain(x => x.PropertyName == nameof(AgentToolPolicyRule.FunctionName));
    }

    [Fact]
    public async Task Regex_and_number_conditions_should_be_validated()
    {
        static AgentToolPolicyRule CreateRule(ToolPolicyOperator op, string value) =>
            new()
            {
                PluginName = "Server",
                FunctionName = "Run",
                Effect = ToolPolicyEffect.Deny,
                Condition = new ToolPolicyArgumentCondition
                {
                    ArgumentName = "mode",
                    Operator = op,
                    Value = value
                }
            };

        (await Validator.ValidateAsync(CreateRule(ToolPolicyOperator.Matches, "^a+$"))).IsValid.ShouldBeTrue();
        (await Validator.ValidateAsync(CreateRule(ToolPolicyOperator.Matches, "(unclosed"))).IsValid.ShouldBeFalse();
        (await Validator.ValidateAsync(CreateRule(ToolPolicyOperator.GreaterThan, "2.5"))).IsValid.ShouldBeTrue();
        (await Validator.ValidateAsync(CreateRule(ToolPolicyOperator.GreaterThan, "two"))).IsValid.ShouldBeFalse();
        (await Validator.ValidateAsync(CreateRule(ToolPolicyOperator.EqualTo, "any text"))).IsValid.ShouldBeTrue();
    }

    [Fact]
    public async Task Condition_should_require_argument_and_value()
    {
        var result = await Validator.ValidateAsync(
            new AgentToolPolicyRule
            {
                PluginName = "Server",
                FunctionName = "Run",
                Effect = ToolPolicyEffect.Deny,
                Condition = new ToolPolicyArgumentCondition
                {
                    ArgumentName = "",
                    Operator = ToolPolicyOperator.EqualTo,
                    Value = ""
                }
            }
        );

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(x => x.PropertyName == nameof(AgentToolPolicyRule.Condition) + "." + nameof(ToolPolicyArgumentCondition.ArgumentName));
        result.Errors.ShouldContain(x => x.PropertyName == nameof(AgentToolPolicyRule.Condition) + "." + nameof(ToolPolicyArgumentCondition.Value));
    }

    [Fact]
    public async Task Time_window_should_be_validated()
    {
        static AgentToolPolicyRule CreateRule(ToolPolicyTimeWindow window) =>
            new()
            {
                PluginName = "Server",
                FunctionName = "Run",
                Effect = ToolPolicyEffect.Deny,
                TimeWindow = window
            };

        (await Validator.ValidateAsync(CreateRule(new ToolPolicyTimeWindow { TimeZoneId = "UTC", Days = [DayOfWeek.Monday] })))
            .IsValid.ShouldBeTrue();
        (await Validator.ValidateAsync(CreateRule(new ToolPolicyTimeWindow { TimeZoneId = "Mars/Olympus" })))
            .IsValid.ShouldBeFalse();
        (await Validator.ValidateAsync(CreateRule(new ToolPolicyTimeWindow { Days = [DayOfWeek.Monday, DayOfWeek.Monday] })))
            .IsValid.ShouldBeFalse();
        (await Validator.ValidateAsync(CreateRule(new ToolPolicyTimeWindow { Days = [(DayOfWeek) 99] })))
            .IsValid.ShouldBeFalse();
        (await Validator.ValidateAsync(CreateRule(new ToolPolicyTimeWindow { StartTime = TimeSpan.FromHours(-1) })))
            .IsValid.ShouldBeFalse();
        (await Validator.ValidateAsync(CreateRule(new ToolPolicyTimeWindow { EndTime = TimeSpan.FromHours(25) })))
            .IsValid.ShouldBeFalse();
    }
}