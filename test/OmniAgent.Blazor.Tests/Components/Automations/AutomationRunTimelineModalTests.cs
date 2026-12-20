using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using NSubstitute;
using OmniAgent.Agents;
using Shouldly;
using Volo.Abp.AspNetCore.Components.ExceptionHandling;
using Xunit;

namespace OmniAgent.Blazor.Components.Pages.Automations;

public class AutomationRunTimelineModalTests : AutomationComponentTestBase
{
    private readonly IAutomationRunAppService _runService = Substitute.For<IAutomationRunAppService>();

    public AutomationRunTimelineModalTests()
    {
        ((IServiceCollection) Services).AddSingleton(_runService);
    }

    [Fact]
    public async Task Modal_Should_Show_The_Run_With_Its_Steps_And_Tool_Calls()
    {
        var run = CreateRun();
        _runService.GetAsync(run.Id).Returns(run);

        var provider = await ShowModalAsync(run.Id);

        provider.WaitForAssertion(() => provider.Markup.ShouldContain("Fetch invoices"));
        provider.Markup.ShouldContain("WebhookReceived");
        provider.Markup.ShouldContain("DryRun");
        provider.Markup.ShouldContain("Server.DeleteItem");
        provider.Markup.ShouldContain("Enum:AutomationToolCallDecision.3");
        provider.Markup.ShouldContain("Step failed");
        provider.Markup.ShouldContain("Summarized output");
        provider.Markup.ShouldContain("Run failed");
        provider.Markup.ShouldContain("RetryCountFormat");
    }

    [Fact]
    public async Task Modal_Should_Inform_And_Close_When_The_Run_Cannot_Be_Loaded()
    {
        var runId = Guid.NewGuid();
        _runService.GetAsync(runId).Returns<AutomationRunDto>(_ => throw new InvalidOperationException("gone"));

        var provider = await ShowModalAsync(runId);

        provider.WaitForAssertion(
            () => UserExceptionInformer.Received(1).InformAsync(
                Arg.Is<UserExceptionInformerContext>(x => x.Exception.Message == "gone")
            )
        );
        provider.WaitForAssertion(() => provider.Markup.ShouldNotContain("Run details"));
    }

    [Fact]
    public async Task Close_Should_Close_The_Dialog()
    {
        var run = CreateRun();
        _runService.GetAsync(run.Id).Returns(run);

        var provider = await ShowModalAsync(run.Id);
        provider.WaitForElement("button");
        await provider.InvokeAsync(() => provider.FindAll("button").Single(x => x.TextContent.Contains("Close")).Click());

        provider.WaitForAssertion(() => provider.FindAll("button").Any(x => x.TextContent.Contains("Close")).ShouldBeFalse());
    }

    private async Task<IRenderedComponent<MudDialogProvider>> ShowModalAsync(Guid runId)
    {
        var provider = Render<MudDialogProvider>();

        await provider.InvokeAsync(
            () => provider.Services.GetRequiredService<IDialogService>().ShowAsync<AutomationRunTimelineModal>(
                "Run details",
                new DialogParameters { [nameof(AutomationRunTimelineModal.RunId)] = runId }
            )
        );

        return provider;
    }

    private static AutomationRunDto CreateRun() =>
        new()
        {
            Id = Guid.NewGuid(),
            AgentId = Guid.NewGuid(),
            AutomationId = Guid.NewGuid(),
            AutomationName = "Nightly",
            TriggerType = AutomationType.EventTriggered,
            TriggerEventName = "WebhookReceived",
            IsDryRun = true,
            ErrorMessage = "Run failed",
            StartTime = new DateTime(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc),
            Status = AutomationRunStatus.Failed,
            Steps = new List<AutomationStepRunDto>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    Order = 1,
                    Name = "Fetch invoices",
                    Status = AutomationStepStatus.Failed,
                    Duration = TimeSpan.FromSeconds(3),
                    RetryCount = 2,
                    ErrorMessage = "Step failed",
                    OutputSummary = "Summarized output",
                    ToolCalls = new List<AutomationToolCallDto>
                    {
                        new()
                        {
                            Id = Guid.NewGuid(),
                            PluginName = "Server",
                            FunctionName = "DeleteItem",
                            Success = false,
                            Decision = AutomationToolCallDecision.DeniedByPolicy,
                            ArgumentsSummary = "{\"id\":\"1\"}",
                            ErrorMessage = "Tool failed"
                        }
                    }
                }
            }
        };
}