using System;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;
using OmniAgent.Agents;
using OmniAgent.Data;
using Shouldly;
using Xunit;

namespace OmniAgent.Blazor.Components.Pages.Automations;

public class AutomationRunHistoryTests : AutomationComponentTestBase
{
    private static readonly Guid AutomationId = Guid.NewGuid();
    private static readonly Guid AgentId = Guid.NewGuid();

    private readonly IAutomationAppService _automationService = Substitute.For<IAutomationAppService>();
    private readonly IDialogService _dialogService = Substitute.For<IDialogService>();

    public AutomationRunHistoryTests()
    {
        ((IServiceCollection) Services).AddSingleton(_automationService);
        ((IServiceCollection) Services).AddSingleton(_dialogService);
    }

    [Fact]
    public void History_Should_Show_The_Empty_State_When_There_Are_No_Runs()
    {
        _automationService.GetRunsAsync(Arg.Any<AutomationRunListRequestDto>())
            .Returns(new PagedListDto<AutomationRunDto>());

        var cut = RenderHistory();

        cut.Markup.ShouldContain("RunHistoryEmpty");
    }

    [Fact]
    public async Task A_Running_Run_Should_Offer_Cancel_And_Cancelling_Should_Reload_The_History()
    {
        var run = CreateRun(AutomationRunStatus.Running);
        _automationService.GetRunsAsync(Arg.Any<AutomationRunListRequestDto>()).Returns(Page(run));

        var cut = RenderHistory();

        cut.FindAll("button").Any(x => x.TextContent.Contains("RunAgain")).ShouldBeFalse();
        await cut.InvokeAsync(() => cut.FindAll("button").Single(x => x.TextContent.Contains("CancelRun")).Click());

        await _automationService.Received(1).CancelRunAsync(run.Id);
        await _automationService.Received(2).GetRunsAsync(Arg.Any<AutomationRunListRequestDto>());
        await Notify.Received(1).Success("RunCancelRequested", null, null);
    }

    [Fact]
    public async Task A_Finished_Run_Should_Only_Offer_Rerun_When_It_Is_Allowed()
    {
        var run = CreateRun(AutomationRunStatus.Completed);
        _automationService.GetRunsAsync(Arg.Any<AutomationRunListRequestDto>()).Returns(Page(run));

        RenderHistory(canTrigger: false).FindAll("button").Any(x => x.TextContent.Contains("RunAgain")).ShouldBeFalse();

        _automationService.ClearReceivedCalls();
        var cut = RenderHistory(canTrigger: true);
        await cut.InvokeAsync(() => cut.FindAll("button").Single(x => x.TextContent.Contains("RunAgain")).Click());

        await _automationService.Received(1).RerunAsync(run.Id);
        await _automationService.Received(2).GetRunsAsync(Arg.Any<AutomationRunListRequestDto>());
        await Notify.Received(1).Success("AutomationTriggeredSuccessfully", null, null);
    }

    [Fact]
    public async Task A_Resumable_Run_Should_Offer_Resume_And_Resuming_Should_Reload_The_History()
    {
        var run = CreateRun(AutomationRunStatus.Failed, canResume: true);
        _automationService.GetRunsAsync(Arg.Any<AutomationRunListRequestDto>()).Returns(Page(run));

        var cut = RenderHistory();
        await cut.InvokeAsync(() => cut.FindAll("button").Single(x => x.TextContent.Contains("ResumeRun")).Click());

        await _automationService.Received(1).ResumeAsync(run.Id);
        await _automationService.Received(2).GetRunsAsync(Arg.Any<AutomationRunListRequestDto>());
        await Notify.Received(1).Success("ResumeTriggeredSuccessfully", null, null);
    }

    [Fact]
    public void Resume_Should_Not_Be_Offered_When_The_Run_Cannot_Be_Resumed()
    {
        var run = CreateRun(AutomationRunStatus.Failed);
        _automationService.GetRunsAsync(Arg.Any<AutomationRunListRequestDto>()).Returns(Page(run));

        RenderHistory().FindAll("button").Any(x => x.TextContent.Contains("ResumeRun")).ShouldBeFalse();
    }

    [Fact]
    public void Details_Should_Expand_The_Steps_Of_The_Run()
    {
        var run = CreateRun(
            AutomationRunStatus.Completed,
            steps:
            [
                new AutomationStepRunDto
                {
                    Id = Guid.NewGuid(),
                    Order = 1,
                    Name = "Classify the file",
                    TargetAgentName = "Tester",
                    Status = AutomationStepStatus.Completed
                }
            ]
        );
        _automationService.GetRunsAsync(Arg.Any<AutomationRunListRequestDto>()).Returns(Page(run));

        var cut = RenderHistory();

        cut.Markup.ShouldNotContain("Classify the file");

        cut.FindAll("button").Single(x => x.TextContent.Contains("Details")).Click();

        cut.Markup.ShouldContain("Classify the file");
        cut.Markup.ShouldContain("Tester");
    }

    [Fact]
    public async Task Step_Details_Should_Open_The_Timeline_Dialog_For_The_Agent_Run()
    {
        var step = new AutomationStepRunDto
        {
            Id = Guid.NewGuid(),
            Order = 1,
            Name = "Classify the file",
            AgentRunId = Guid.NewGuid(),
            Status = AutomationStepStatus.Completed
        };
        var run = CreateRun(AutomationRunStatus.Completed, steps: [step]);
        _automationService.GetRunsAsync(Arg.Any<AutomationRunListRequestDto>()).Returns(Page(run));
        _dialogService.ShowAsync<AgentRunTimelineModal>(
                Arg.Any<string>(),
                Arg.Any<DialogParameters>(),
                Arg.Any<DialogOptions>()
            )
            .Returns(Substitute.For<IDialogReference>());

        var cut = RenderHistory();
        cut.FindAll("button").Single(x => x.TextContent.Contains("Details")).Click();
        await cut.InvokeAsync(() => cut.Find("button[aria-label='RunDetails']").Click());

        await _dialogService.Received(1).ShowAsync<AgentRunTimelineModal>(
            Arg.Any<string>(),
            Arg.Is<DialogParameters>(x => x[nameof(AgentRunTimelineModal.RunId)]!.Equals(step.AgentRunId)),
            Arg.Any<DialogOptions>()
        );
    }

    private IRenderedComponent<AutomationRunHistory> RenderHistory(bool canTrigger = true) =>
        Render<AutomationRunHistory>(
            parameters => parameters
                .Add(x => x.AutomationId, AutomationId)
                .Add(x => x.CanTrigger, canTrigger)
        );

    private static PagedListDto<AutomationRunDto> Page(params AutomationRunDto[] runs) =>
        new(runs, runs.Length, 5);

    private static AutomationRunDto CreateRun(
        AutomationRunStatus status,
        bool canResume = false,
        AutomationStepRunDto[]? steps = null) =>
        new()
        {
            Id = Guid.NewGuid(),
            AutomationId = AutomationId,
            AutomationName = "Nightly",
            TriggerType = AutomationType.Manual,
            StartTime = new DateTime(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc),
            Status = status,
            CanResume = canResume,
            Steps = steps?.ToList() ?? []
        };
}