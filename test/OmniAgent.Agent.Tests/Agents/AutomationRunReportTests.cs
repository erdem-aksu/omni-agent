using System;
using System.Collections.Generic;
using System.Linq;
using OmniAgent.Agents.Execution;
using Shouldly;
using Xunit;

namespace OmniAgent.Agents;

public class AutomationRunReportTests
{
    [Fact]
    public void Trigger_values_should_be_stored_intact_so_a_rerun_can_replay_them()
    {
        var context = CreateContext(
            new Dictionary<string, string?> { ["message"] = "hello world", ["count"] = "42" },
            new Dictionary<string, string?> { ["Name"] = "Ada" }
        );

        var run = AutomationRunReport.CreateStarted(context);

        run.TriggerEventData.ShouldBe(new Dictionary<string, string?> { ["message"] = "hello world", ["count"] = "42" });
        run.TriggerParameters.ShouldBe(new Dictionary<string, string?> { ["Name"] = "Ada" });
    }

    [Fact]
    public void Secret_looking_keys_should_be_left_out_of_the_stored_trigger()
    {
        var context = CreateContext(
            new Dictionary<string, string?>
            {
                ["message"] = "hello",
                ["apiKey"] = "abc",
                ["Authorization"] = "Bearer x"
            },
            new Dictionary<string, string?> { ["password"] = "hunter2", ["Name"] = "Ada" }
        );

        var run = AutomationRunReport.CreateStarted(context);

        run.TriggerEventData.Keys.ShouldBe(["message"]);
        run.TriggerParameters.Keys.ShouldBe(["Name"]);
    }

    [Fact]
    public void Values_that_embed_a_credential_should_be_dropped_instead_of_stored_masked()
    {
        const string secret = "sk-abcdefghijklmnopqrstuvwx";
        var context = CreateContext(
            new Dictionary<string, string?> { ["message"] = $"use {secret}", ["safe"] = "plain" },
            []
        );

        var run = AutomationRunReport.CreateStarted(context);

        run.TriggerEventData.ShouldBe(new Dictionary<string, string?> { ["safe"] = "plain" });
        run.TriggerEventData.Values.ShouldNotContain(x => x != null && x.Contains("REDACTED", StringComparison.Ordinal));
    }

    [Fact]
    public void Step_output_summary_should_list_the_target_run_ids_of_a_delegation()
    {
        var childRunId = Guid.NewGuid();
        var context = CreateContext([], []);
        context.Automation.Steps = [new AutomationStepDto { Order = 1, Name = "Delegate" }];
        context.StepResults[1] = new StepExecutionResult
        {
            Success = true,
            Result = "the target output",
            ChildRunIds = [childRunId]
        };

        var run = AutomationRunReport.CreateFinished(
            context,
            AutomationExecutionResult.CreateSuccess([context.StepResults[1]], "done")
        );

        var step = run.Steps.ShouldHaveSingleItem();
        step.OutputSummary.ShouldNotBeNull().ShouldContain("the target output");
        step.OutputSummary.ShouldContain(childRunId.ToString());
    }

    private static AutomationExecutionContext CreateContext(
        Dictionary<string, string?> eventData,
        Dictionary<string, string?> parameters) =>
        new()
        {
            Automation = new AutomationDto
            {
                Id = Guid.NewGuid(),
                Name = "Nightly",
                Type = AutomationType.EventTriggered
            },
            GlobalContext = new Dictionary<string, object?>
            {
                ["EventName"] = "WebhookReceived",
                ["EventData"] = eventData
            },
            UserContext = parameters.ToDictionary(x => x.Key, x => (object?) x.Value)
        };
}