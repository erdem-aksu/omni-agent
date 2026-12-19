using System;
using System.Collections.Generic;
using OmniAgent.Agents.Plugins;
using OmniAgent.Agents.ToolPolicies;
using Shouldly;
using Xunit;

namespace OmniAgent.Plugins;

public class ToolPolicyEvaluatorTests
{
    [Theory]
    [InlineData("*", "Server", true)]
    [InlineData("", "Server", true)]
    [InlineData("Server", "Server", true)]
    [InlineData("serv*", "Server", true)]
    [InlineData("*Tool", "ReadTool", true)]
    [InlineData("S*r", "Server", true)]
    [InlineData("Other", "Server", false)]
    [InlineData("S?rver", "Server", false)]
    [InlineData("Read", "ReadTool", false)]
    public void Wildcard_matching_should_be_case_insensitive_and_support_stars(string pattern, string text, bool expected) =>
        ToolPolicyEvaluator.IsWildcardMatch(pattern, text).ShouldBe(expected);

    [Fact]
    public void First_enabled_matching_rule_should_win()
    {
        var rules = new List<AgentToolPolicyRule>
        {
            CreateRule(ToolPolicyEffect.Allow, enabled: false, name: "Disabled", plugin: "Server", function: "Read*"),
            CreateRule(ToolPolicyEffect.Deny, name: "Block server", plugin: "Server", function: "*"),
            CreateRule(ToolPolicyEffect.Allow, name: "Allow reads", plugin: "Server", function: "Read*")
        };

        var match = ToolPolicyEvaluator.Evaluate(rules, "Server", "ReadTool", null, DateTimeOffset.UtcNow);

        match.ShouldNotBeNull();
        match.Rule.Effect.ShouldBe(ToolPolicyEffect.Deny);
        match.Position.ShouldBe(2);
        match.Label.ShouldBe("#2 'Block server'");
    }

    [Fact]
    public void Non_matching_rules_should_return_null()
    {
        var rules = new List<AgentToolPolicyRule>
        {
            CreateRule(ToolPolicyEffect.Deny, plugin: "Server", function: "Delete*")
        };

        ToolPolicyEvaluator.Evaluate(rules, "Server", "Read", null, DateTimeOffset.UtcNow).ShouldBeNull();
        ToolPolicyEvaluator.Evaluate(rules, "Other", "DeleteItem", null, DateTimeOffset.UtcNow).ShouldBeNull();
    }

    [Fact]
    public void Argument_condition_should_compare_text_operators()
    {
        var arguments = new Dictionary<string, object?>
        {
            ["path"] = "C:\\Temp\\Report.pdf",
            ["mode"] = 10
        };

        ToolPolicyEvaluator.IsConditionMet(CreateCondition("path", ToolPolicyOperator.EqualTo, "c:\\temp\\report.pdf"), arguments).ShouldBeTrue();
        ToolPolicyEvaluator.IsConditionMet(CreateCondition("path", ToolPolicyOperator.NotEqualTo, "other"), arguments).ShouldBeTrue();
        ToolPolicyEvaluator.IsConditionMet(CreateCondition("path", ToolPolicyOperator.Contains, "report"), arguments).ShouldBeTrue();
        ToolPolicyEvaluator.IsConditionMet(CreateCondition("path", ToolPolicyOperator.StartsWith, "c:\\temp"), arguments).ShouldBeTrue();
        ToolPolicyEvaluator.IsConditionMet(CreateCondition("path", ToolPolicyOperator.EndsWith, ".pdf"), arguments).ShouldBeTrue();
        ToolPolicyEvaluator.IsConditionMet(CreateCondition("path", ToolPolicyOperator.Matches, @"\.pdf$"), arguments).ShouldBeTrue();
        ToolPolicyEvaluator.IsConditionMet(CreateCondition("path", ToolPolicyOperator.Matches, "(unclosed"), arguments).ShouldBeFalse();
        ToolPolicyEvaluator.IsConditionMet(CreateCondition("missing", ToolPolicyOperator.EqualTo, "x"), arguments).ShouldBeFalse();
    }

    [Theory]
    [InlineData(ToolPolicyOperator.GreaterThan, "9", true)]
    [InlineData(ToolPolicyOperator.GreaterThan, "11", false)]
    [InlineData(ToolPolicyOperator.GreaterThanOrEqual, "10", true)]
    [InlineData(ToolPolicyOperator.LessThan, "11", true)]
    [InlineData(ToolPolicyOperator.LessThanOrEqual, "10", true)]
    public void Numeric_condition_should_compare_numbers(ToolPolicyOperator op, string expected, bool result) =>
        ToolPolicyEvaluator
            .IsConditionMet(CreateCondition("mode", op, expected), new Dictionary<string, object?> { ["mode"] = 10 })
            .ShouldBe(result);

    [Fact]
    public void Numeric_condition_should_reject_non_numbers() =>
        ToolPolicyEvaluator
            .IsConditionMet(CreateCondition("mode", ToolPolicyOperator.GreaterThan, "ten"), new Dictionary<string, object?> { ["mode"] = 10 })
            .ShouldBeFalse();

    [Fact]
    public void Condition_rule_should_only_match_when_argument_matches()
    {
        var rule = CreateRule(
            ToolPolicyEffect.Deny,
            condition: CreateCondition("mode", ToolPolicyOperator.EqualTo, "delete")
        );
        var rules = new List<AgentToolPolicyRule> { rule };

        ToolPolicyEvaluator
            .Evaluate(rules, "Server", "Run", new Dictionary<string, object?> { ["mode"] = "delete" }, DateTimeOffset.UtcNow)
            .ShouldNotBeNull();
        ToolPolicyEvaluator
            .Evaluate(rules, "Server", "Run", new Dictionary<string, object?> { ["mode"] = "read" }, DateTimeOffset.UtcNow)
            .ShouldBeNull();
    }

    [Fact]
    public void Time_window_should_support_wrapping_past_midnight()
    {
        var window = new ToolPolicyTimeWindow
        {
            Days = [DayOfWeek.Monday],
            StartTime = new TimeSpan(22, 0, 0),
            EndTime = new TimeSpan(2, 0, 0)
        };
        var mondayLate = new DateTimeOffset(2026, 1, 5, 23, 30, 0, TimeSpan.Zero);
        var tuesdayEarly = new DateTimeOffset(2026, 1, 6, 1, 0, 0, TimeSpan.Zero);
        var tuesdayLate = new DateTimeOffset(2026, 1, 6, 2, 0, 0, TimeSpan.Zero);
        var mondayEarly = new DateTimeOffset(2026, 1, 5, 1, 0, 0, TimeSpan.Zero);

        ToolPolicyEvaluator.IsInWindow(window, mondayLate).ShouldBeTrue();
        ToolPolicyEvaluator.IsInWindow(window, tuesdayEarly).ShouldBeTrue();
        ToolPolicyEvaluator.IsInWindow(window, tuesdayLate).ShouldBeFalse();
        ToolPolicyEvaluator.IsInWindow(window, mondayEarly).ShouldBeFalse();
    }

    [Fact]
    public void Time_window_should_use_the_configured_time_zone_and_any_day_when_empty()
    {
        var window = new ToolPolicyTimeWindow
        {
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(17, 0, 0),
            TimeZoneId = "Europe/Istanbul"
        };
        var mondayMorningUtc = new DateTimeOffset(2026, 1, 5, 6, 30, 0, TimeSpan.Zero);
        var mondayEveningUtc = new DateTimeOffset(2026, 1, 5, 15, 0, 0, TimeSpan.Zero);

        ToolPolicyEvaluator.IsInWindow(window, mondayMorningUtc).ShouldBeTrue();
        ToolPolicyEvaluator.IsInWindow(window, mondayEveningUtc).ShouldBeFalse();
    }

    [Fact]
    public void Run_usage_should_match_only_once_the_run_reached_the_threshold()
    {
        var usage = new ToolPolicyRunUsageCondition { MinToolCalls = 2, MinTokens = 100 };
        var tracker = new AutomationRunTracker(AutomationRunBudget.Unlimited);

        ToolPolicyEvaluator.IsRunUsageReached(usage, tracker).ShouldBeFalse();

        tracker.BeginToolCall(new AutomationToolCallRecord { PluginName = "P", FunctionName = "A" });
        tracker.BeginToolCall(new AutomationToolCallRecord { PluginName = "P", FunctionName = "B" });
        ToolPolicyEvaluator.IsRunUsageReached(usage, tracker).ShouldBeFalse();

        tracker.RecordModelRequest(150);
        ToolPolicyEvaluator.IsRunUsageReached(usage, tracker).ShouldBeTrue();
    }

    [Fact]
    public void Run_usage_rule_should_never_match_outside_an_automation_run()
    {
        var rules = new[]
        {
            CreateRule(ToolPolicyEffect.Deny, runUsage: new ToolPolicyRunUsageCondition { MinToolCalls = 1 })
        };

        ToolPolicyEvaluator.Evaluate(rules, "P", "A", null, DateTimeOffset.UtcNow).ShouldBeNull();
        ToolPolicyEvaluator.Evaluate(rules, "P", "A", null, DateTimeOffset.UtcNow, new AutomationRunTracker(AutomationRunBudget.Unlimited))
            .ShouldBeNull();
    }

    private static AgentToolPolicyRule CreateRule(
        ToolPolicyEffect effect,
        bool enabled = true,
        string name = "Rule",
        string plugin = "*",
        string function = "*",
        ToolPolicyArgumentCondition? condition = null,
        ToolPolicyTimeWindow? timeWindow = null,
        ToolPolicyRunUsageCondition? runUsage = null) =>
        new()
        {
            Id = Guid.NewGuid(),
            Name = name,
            IsEnabled = enabled,
            PluginName = plugin,
            FunctionName = function,
            Effect = effect,
            Condition = condition,
            TimeWindow = timeWindow,
            RunUsage = runUsage
        };

    private static ToolPolicyArgumentCondition CreateCondition(string name, ToolPolicyOperator op, string value) =>
        new()
        {
            ArgumentName = name,
            Operator = op,
            Value = value
        };
}