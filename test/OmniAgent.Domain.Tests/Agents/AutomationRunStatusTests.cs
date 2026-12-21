using System;
using Shouldly;
using Xunit;

namespace OmniAgent.Agents;

public class AutomationRunStatusTests
{
    [Fact]
    public void A_completed_run_should_complete_the_automation()
    {
        var automation = new Automation(Guid.NewGuid()) { Status = AutomationStatus.InProgress };

        automation.ApplyRunStatus(AutomationRunStatus.Completed);

        automation.Status.ShouldBe(AutomationStatus.Completed);
    }

    [Fact]
    public void A_completed_run_should_return_an_active_scheduled_automation_to_pending()
    {
        var automation = new Automation(Guid.NewGuid())
        {
            Type = AutomationType.Scheduled,
            Status = AutomationStatus.InProgress,
            IsActive = true,
            NextExecution = DateTime.UtcNow.AddMinutes(5)
        };

        automation.ApplyRunStatus(AutomationRunStatus.Completed);

        automation.Status.ShouldBe(AutomationStatus.Pending);
    }

    [Fact]
    public void A_cancelled_run_should_cancel_the_automation()
    {
        var automation = new Automation(Guid.NewGuid()) { Status = AutomationStatus.InProgress };

        automation.ApplyRunStatus(AutomationRunStatus.Cancelled);

        automation.Status.ShouldBe(AutomationStatus.Cancelled);
    }

    [Fact]
    public void A_cancelled_run_should_return_an_active_scheduled_automation_to_pending()
    {
        var automation = new Automation(Guid.NewGuid())
        {
            Type = AutomationType.Scheduled,
            Status = AutomationStatus.InProgress,
            IsActive = true,
            NextExecution = DateTime.UtcNow.AddMinutes(5)
        };

        automation.ApplyRunStatus(AutomationRunStatus.Cancelled);

        automation.Status.ShouldBe(AutomationStatus.Pending);
    }

    [Fact]
    public void A_failed_run_should_fail_the_automation()
    {
        var automation = new Automation(Guid.NewGuid()) { Status = AutomationStatus.InProgress };

        automation.ApplyRunStatus(AutomationRunStatus.Failed);

        automation.Status.ShouldBe(AutomationStatus.Failed);
    }

    [Fact]
    public void A_running_run_should_leave_the_status_unchanged()
    {
        var automation = new Automation(Guid.NewGuid()) { Status = AutomationStatus.InProgress };

        automation.ApplyRunStatus(AutomationRunStatus.Running);

        automation.Status.ShouldBe(AutomationStatus.InProgress);
    }
}
