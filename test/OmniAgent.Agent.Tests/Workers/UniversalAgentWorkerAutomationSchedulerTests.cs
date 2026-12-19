using System;
using NSubstitute;
using OmniAgent.Agents;
using OmniAgent.Clock;
using Shouldly;
using Volo.Abp.Timing;
using Xunit;

namespace OmniAgent.Workers;

public class UniversalAgentWorkerAutomationSchedulerTests
{
    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private readonly UniversalAgentWorkerTestHost _host = new();

    public UniversalAgentWorkerAutomationSchedulerTests() => _host.Clock.Now.Returns(Start);

    [Theory]
    [InlineData(10, true)]
    [InlineData(5, true)]
    [InlineData(4, false)]
    public void Interval_automation_should_be_ready_once_the_interval_passed(int minutesSinceLastRun, bool expected)
    {
        var automation = CreateAutomation();
        automation.Interval = new DateTimeExpression(TimeSpan.FromMinutes(5));
        automation.LastExecution = Start.AddMinutes(-minutesSinceLastRun);

        _host.Scheduler.IsScheduledAutomationReady(automation, Start).ShouldBe(expected);
    }

    [Fact]
    public void Never_executed_automation_should_count_from_its_creation_time()
    {
        var automation = CreateAutomation();
        automation.Interval = new DateTimeExpression(TimeSpan.FromMinutes(5));
        automation.CreationTime = Start.AddMinutes(-6);

        _host.Scheduler.IsScheduledAutomationReady(automation, Start).ShouldBeTrue();
    }

    [Fact]
    public void Automation_should_wait_for_its_start_date()
    {
        var automation = CreateAutomation();
        automation.Interval = new DateTimeExpression(TimeSpan.FromMinutes(1));
        automation.LastExecution = Start.AddHours(-1);
        automation.StartDate = Start.AddMinutes(1);

        _host.Scheduler.IsScheduledAutomationReady(automation, Start).ShouldBeFalse();
        _host.Scheduler.IsScheduledAutomationReady(automation, Start.AddMinutes(2)).ShouldBeTrue();
    }

    [Fact]
    public void Automation_should_stop_after_its_end_date()
    {
        var automation = CreateAutomation();
        automation.Interval = new DateTimeExpression(TimeSpan.FromMinutes(1));
        automation.LastExecution = Start.AddHours(-1);
        automation.EndDate = Start.AddMinutes(-1);

        _host.Scheduler.IsScheduledAutomationReady(automation, Start).ShouldBeFalse();
    }

    [Fact]
    public void Automation_without_interval_or_cron_should_never_be_ready()
    {
        var automation = CreateAutomation();
        automation.LastExecution = Start.AddYears(-1);

        _host.Scheduler.IsScheduledAutomationReady(automation, Start).ShouldBeFalse();
    }

    [Theory]
    [InlineData(6, true)]
    [InlineData(4, false)]
    public void Cron_automation_should_be_ready_after_the_next_occurrence(int minutesLater, bool expected)
    {
        var automation = CreateAutomation();
        automation.Cron = "*/5 * * * *";
        automation.LastExecution = Start;

        _host.Scheduler.IsScheduledAutomationReady(automation, Start.AddMinutes(minutesLater)).ShouldBe(expected);
    }

    [Fact]
    public void Cron_should_be_evaluated_in_the_automation_time_zone()
    {
        var zone = TimeZoneInfo.CreateCustomTimeZone("Test", TimeSpan.FromHours(3), "Test", "Test");
        var timezoneProvider = Substitute.For<ITimezoneProvider>();
        timezoneProvider.GetTimeZoneInfo("Test").Returns(zone);
        var scheduler = new UniversalAgentWorkerAutomationScheduler(
            _host.Clock,
            timezoneProvider,
            _host.Configuration,
            null!
        );
        var automation = CreateAutomation();
        automation.Cron = "0 9 * * *";
        automation.TimeZone = "Test";

        scheduler.CalculateNextExecution(automation, Start).ShouldBe(Start.AddHours(6));
    }

    [Fact]
    public void Next_execution_should_follow_the_interval()
    {
        var automation = CreateAutomation();
        automation.Interval = new DateTimeExpression(TimeSpan.FromMinutes(30));

        _host.Scheduler.CalculateNextExecution(automation, Start).ShouldBe(Start.AddMinutes(30));
    }

    [Fact]
    public void Next_execution_should_follow_the_cron_expression()
    {
        var automation = CreateAutomation();
        automation.Cron = "0 * * * *";

        _host.Scheduler.CalculateNextExecution(automation, Start).ShouldBe(Start.AddHours(1));
    }

    [Theory]
    [InlineData(AutomationType.Manual)]
    [InlineData(AutomationType.Api)]
    [InlineData(AutomationType.FileWatcher)]
    [InlineData(AutomationType.EventTriggered)]
    public void Only_scheduled_automations_should_have_a_next_execution(AutomationType type)
    {
        var automation = CreateAutomation();
        automation.Type = type;
        automation.Interval = new DateTimeExpression(TimeSpan.FromMinutes(30));

        _host.Scheduler.CalculateNextExecution(automation, Start).ShouldBeNull();
    }

    [Fact]
    public void Scheduled_automation_without_interval_or_cron_should_have_no_next_execution()
    {
        _host.Scheduler.CalculateNextExecution(CreateAutomation(), Start).ShouldBeNull();
    }

    [Fact]
    public void Next_run_should_be_scheduled_only_for_recurring_scheduled_automations_before_their_end_date()
    {
        var recurring = CreateAutomation();
        recurring.Cron = "0 * * * *";
        var ended = CreateAutomation();
        ended.Cron = "0 * * * *";
        ended.EndDate = Start;
        var manual = CreateAutomation();
        manual.Type = AutomationType.Manual;
        manual.Cron = "0 * * * *";

        _host.Scheduler.ShouldScheduleNextExecution(recurring).ShouldBeTrue();
        _host.Scheduler.ShouldScheduleNextExecution(ended).ShouldBeFalse();
        _host.Scheduler.ShouldScheduleNextExecution(manual).ShouldBeFalse();
        _host.Scheduler.ShouldScheduleNextExecution(CreateAutomation()).ShouldBeFalse();
    }

    [Fact]
    public void Scheduled_automations_should_be_tracked_until_cleared()
    {
        _host.Scheduler.AddScheduledAutomation(CreateAutomation());
        _host.Scheduler.AddScheduledAutomation(CreateAutomation());

        _host.Scheduler.ScheduledAutomations.Count.ShouldBe(2);

        _host.Scheduler.ClearScheduledAutomations();

        _host.Scheduler.ScheduledAutomations.ShouldBeEmpty();
    }

    private static AutomationDto CreateAutomation() =>
        new()
        {
            Id = Guid.NewGuid(),
            Name = "Nightly",
            Description = "Runs",
            Type = AutomationType.Scheduled,
            CreationTime = Start
        };
}