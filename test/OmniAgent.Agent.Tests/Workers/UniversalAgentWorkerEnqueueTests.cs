using System;
using System.Threading;
using System.Threading.Tasks;
using OmniAgent.Agents;
using OmniAgent.Agents.Execution;
using Shouldly;
using Xunit;

namespace OmniAgent.Workers;

public class UniversalAgentWorkerEnqueueTests
{
    private readonly UniversalAgentWorkerTestHost _host = new();

    [Fact]
    public async Task Scheduled_automation_should_be_queued_only_once_while_it_is_pending()
    {
        var automation = CreateAutomation(AutomationType.Scheduled);

        var first = _host.Worker.EnqueueAutomationAsync(CreateContext(automation), CancellationToken.None);
        var second = await _host.Worker.EnqueueAutomationAsync(CreateContext(automation), CancellationToken.None);

        first.IsCompleted.ShouldBeFalse();
        second.Success.ShouldBeFalse();
        second.Message.ShouldBe("Scheduled automation is already queued or running.");
    }

    [Fact]
    public async Task Different_scheduled_automations_should_both_be_queued()
    {
        var first = _host.Worker.EnqueueAutomationAsync(CreateContext(CreateAutomation(AutomationType.Scheduled)), CancellationToken.None);
        var second = _host.Worker.EnqueueAutomationAsync(CreateContext(CreateAutomation(AutomationType.Scheduled)), CancellationToken.None);

        await Task.Yield();

        first.IsCompleted.ShouldBeFalse();
        second.IsCompleted.ShouldBeFalse();
    }

    [Theory]
    [InlineData(AutomationType.Manual)]
    [InlineData(AutomationType.Api)]
    [InlineData(AutomationType.EventTriggered)]
    [InlineData(AutomationType.FileWatcher)]
    public async Task Triggered_automation_should_be_queued_again_for_every_trigger(AutomationType type)
    {
        var automation = CreateAutomation(type);

        var first = _host.Worker.EnqueueAutomationAsync(CreateContext(automation), CancellationToken.None);
        var second = _host.Worker.EnqueueAutomationAsync(CreateContext(automation), CancellationToken.None);

        await Task.Yield();

        first.IsCompleted.ShouldBeFalse();
        second.IsCompleted.ShouldBeFalse();
    }

    private static AutomationDto CreateAutomation(AutomationType type) =>
        new()
        {
            Id = Guid.NewGuid(),
            Name = "Nightly",
            Description = "Runs",
            Type = type
        };

    private static AutomationExecutionContext CreateContext(AutomationDto automation) => new() { Automation = automation };
}