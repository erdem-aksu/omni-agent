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

public class AgentRunHistoryTests : AutomationComponentTestBase
{
    private static readonly Guid AutomationId = Guid.NewGuid();
    private static readonly Guid AgentId = Guid.NewGuid();

    private readonly IAgentRunAppService _runService = Substitute.For<IAgentRunAppService>();
    private readonly IAutomationAppService _automationService = Substitute.For<IAutomationAppService>();
    private readonly IDialogService _dialogService = Substitute.For<IDialogService>();

    public AgentRunHistoryTests()
    {
        ((IServiceCollection) Services).AddSingleton(_runService);
        ((IServiceCollection) Services).AddSingleton(_automationService);
        ((IServiceCollection) Services).AddSingleton(_dialogService);
    }

    [Fact]
    public void History_Should_Show_The_Empty_State_When_There_Are_No_Runs()
    {
        _runService.GetPagedListAsync(Arg.Any<AgentRunListRequestDto>())
            .Returns(new PagedListDto<AgentRunDto>());

        var cut = RenderHistory();

        cut.Markup.ShouldContain("RunHistoryEmpty");
    }

    [Fact]
    public async Task A_Running_Run_Should_Offer_Cancel_And_Cancelling_Should_Reload_The_History()
    {
        var run = CreateRun(AgentRunStatus.Running);
        _runService.GetPagedListAsync(Arg.Any<AgentRunListRequestDto>()).Returns(Page(run));

        var cut = RenderHistory();

        cut.FindAll("button").Any(x => x.TextContent.Contains("RunAgain")).ShouldBeFalse();
        await cut.InvokeAsync(() => cut.FindAll("button").Single(x => x.TextContent.Contains("CancelRun")).Click());

        await _runService.Received(1).CancelAsync(run.Id);
        await _runService.Received(2).GetPagedListAsync(Arg.Any<AgentRunListRequestDto>());
        await Notify.Received(1).Success("RunCancelRequested", null, null);
    }

    [Fact]
    public async Task A_Finished_Run_Should_Only_Offer_Rerun_When_It_Is_Allowed()
    {
        var run = CreateRun(AgentRunStatus.Completed);
        _runService.GetPagedListAsync(Arg.Any<AgentRunListRequestDto>()).Returns(Page(run));

        RenderHistory(canTrigger: false).FindAll("button").Any(x => x.TextContent.Contains("RunAgain")).ShouldBeFalse();

        _runService.ClearReceivedCalls();
        var cut = RenderHistory(canTrigger: true);
        await cut.InvokeAsync(() => cut.FindAll("button").Single(x => x.TextContent.Contains("RunAgain")).Click());

        await _automationService.Received(1).RerunAsync(run.Id);
        await _runService.Received(2).GetPagedListAsync(Arg.Any<AgentRunListRequestDto>());
        await Notify.Received(1).Success("AutomationTriggeredSuccessfully", null, null);
    }

    [Fact]
    public async Task A_Resumable_Run_Should_Offer_Resume_And_Resuming_Should_Reload_The_History()
    {
        var run = CreateRun(AgentRunStatus.Failed, canResume: true);
        _runService.GetPagedListAsync(Arg.Any<AgentRunListRequestDto>()).Returns(Page(run));

        var cut = RenderHistory();
        await cut.InvokeAsync(() => cut.FindAll("button").Single(x => x.TextContent.Contains("ResumeRun")).Click());

        await _automationService.Received(1).ResumeAsync(run.Id);
        await _runService.Received(2).GetPagedListAsync(Arg.Any<AgentRunListRequestDto>());
        await Notify.Received(1).Success("ResumeTriggeredSuccessfully", null, null);
    }

    [Fact]
    public void Resume_Should_Not_Be_Offered_When_The_Run_Cannot_Be_Resumed()
    {
        var run = CreateRun(AgentRunStatus.Failed);
        _runService.GetPagedListAsync(Arg.Any<AgentRunListRequestDto>()).Returns(Page(run));

        RenderHistory().FindAll("button").Any(x => x.TextContent.Contains("ResumeRun")).ShouldBeFalse();
    }

    [Fact]
    public async Task Emergency_Stop_Should_Only_Cancel_All_Runs_After_Confirmation()
    {
        _runService.GetPagedListAsync(Arg.Any<AgentRunListRequestDto>()).Returns(new PagedListDto<AgentRunDto>());
        Message.Confirm("EmergencyStopConfirm", null, null).Returns(false, true);

        var cut = RenderHistory();

        await cut.InvokeAsync(() => cut.FindAll("button").Single(x => x.TextContent.Contains("EmergencyStop")).Click());
        await _runService.DidNotReceive().CancelAllAsync(Arg.Any<Guid>());

        await cut.InvokeAsync(() => cut.FindAll("button").Single(x => x.TextContent.Contains("EmergencyStop")).Click());
        await _runService.Received(1).CancelAllAsync(AgentId);
        await Notify.Received(1).Success("EmergencyStopRequested", null, null);
    }

    [Fact]
    public async Task Details_Should_Open_The_Timeline_Dialog_For_The_Run()
    {
        var run = CreateRun(AgentRunStatus.Completed);
        _runService.GetPagedListAsync(Arg.Any<AgentRunListRequestDto>()).Returns(Page(run));
        _dialogService.ShowAsync<AgentRunTimelineModal>(
                Arg.Any<string>(),
                Arg.Any<DialogParameters>(),
                Arg.Any<DialogOptions>()
            )
            .Returns(Substitute.For<IDialogReference>());

        var cut = RenderHistory();
        await cut.InvokeAsync(() => cut.FindAll("button").Single(x => x.TextContent.Contains("Details")).Click());

        await _dialogService.Received(1).ShowAsync<AgentRunTimelineModal>(
            Arg.Any<string>(),
            Arg.Is<DialogParameters>(x => x[nameof(AgentRunTimelineModal.RunId)]!.Equals(run.Id)),
            Arg.Any<DialogOptions>()
        );
    }

    private IRenderedComponent<AgentRunHistory> RenderHistory(bool canTrigger = true) =>
        Render<AgentRunHistory>(
            parameters => parameters
                .Add(x => x.AutomationId, AutomationId)
                .Add(x => x.AgentId, AgentId)
                .Add(x => x.CanTrigger, canTrigger)
        );

    private static PagedListDto<AgentRunDto> Page(params AgentRunDto[] runs) =>
        new(runs, runs.Length, 5);

    private static AgentRunDto CreateRun(AgentRunStatus status, bool canResume = false) =>
        new()
        {
            Id = Guid.NewGuid(),
            AgentId = AgentId,
            AutomationId = AutomationId,
            AutomationName = "Nightly",
            TriggerType = AutomationType.Manual,
            StartTime = new DateTime(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc),
            Status = status,
            CanResume = canResume
        };
}