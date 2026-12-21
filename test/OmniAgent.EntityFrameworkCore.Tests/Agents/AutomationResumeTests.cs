using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.EntityFrameworkCore;
using OmniAgent.Nodes;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Identity;
using Xunit;

namespace OmniAgent.Agents;

[Collection(OmniAgentTestConsts.CollectionDefinitionName)]
public class AutomationResumeTests : OmniAgentEntityFrameworkCoreTestBase
{
    private static readonly Guid CurrentUserId = Guid.Parse("2e701e62-0953-4dd3-910b-dc6cc93ccb0d");

    private IAutomationAppService AutomationService => ServiceProvider.GetRequiredService<IAutomationAppService>();

    private IAgentRunAppService RunService => ServiceProvider.GetRequiredService<IAgentRunAppService>();

    private IRepository<AgentRun, Guid> Runs => ServiceProvider.GetRequiredService<IRepository<AgentRun, Guid>>();

    private IRepository<Automation, Guid> Automations => ServiceProvider.GetRequiredService<IRepository<Automation, Guid>>();

    [Fact]
    public async Task Resume_Should_Seed_The_Completed_And_Side_Effect_Steps_And_Link_The_Parent()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var (_, automation) = await CreateAutomationAsync();
                var run = await CreateRunAsync(automation, AgentRunStatus.Failed, StepRun(1, AgentStepStatus.Completed, "one", duration: TimeSpan.FromSeconds(2), retryCount: 1), StepRun(2, AgentStepStatus.Failed), StepRun(3, AgentStepStatus.Failed, sideEffect: true), StepRun(4, AgentStepStatus.Skipped));
                run.TriggerEventData = new Dictionary<string, string?> { ["message"] = "hello", ["card"] = "card [REDACTED:card]" };
                await Runs.UpdateAsync(run, autoSave: true);
                var previousEndTime = run.EndTime;
                var resumes = new List<AutomationResumeEventData>();

                using (Subscribe<AutomationResumeEventData>(resumes.Add))
                {
                    await AutomationService.ResumeAsync(run.Id);
                }

                var resume = resumes.ShouldHaveSingleItem();
                resume.AgentId.ShouldBe(run.AgentId);
                resume.AutomationId.ShouldBe(automation.Id);
                resume.ParentRunId.ShouldBe(run.Id);
                resume.TriggerEventName.ShouldBe(run.TriggerEventName);
                resume.EventData.ShouldBe(new Dictionary<string, string?> { ["message"] = "hello" });
                resume.Parameters.ShouldBe(run.TriggerParameters);

                var seeded = resume.Steps.OrderBy(x => x.Order).ToList();
                seeded.Select(x => x.Order).ShouldBe([1, 3]);
                seeded[0].Success.ShouldBeTrue();
                seeded[0].Result.ShouldBe("one");
                seeded[0].Duration.ShouldBe(TimeSpan.FromSeconds(2));
                seeded[0].RetryCount.ShouldBe(1);
                seeded[1].Success.ShouldBeFalse();
                seeded[1].SideEffectCompleted.ShouldBeTrue();

                var stored = await Runs.GetAsync(run.Id);
                stored.Status.ShouldBe(AgentRunStatus.Failed);
                stored.EndTime.ShouldBe(previousEndTime);
            }
        );
    }

    [Fact]
    public async Task Resume_Should_Reject_A_Run_That_Is_Not_Resumable()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var (_, automation) = await CreateAutomationAsync();
                var run = await CreateRunAsync(automation, AgentRunStatus.Completed, StepRun(1, AgentStepStatus.Completed));
                var resumes = new List<AutomationResumeEventData>();

                using (Subscribe<AutomationResumeEventData>(resumes.Add))
                {
                    await Should.ThrowAsync<UserFriendlyException>(() => AutomationService.ResumeAsync(run.Id));
                }

                resumes.ShouldBeEmpty();
            }
        );
    }

    [Fact]
    public async Task Resume_Should_Reject_A_Run_Without_A_Completed_Step()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var (_, automation) = await CreateAutomationAsync();
                var run = await CreateRunAsync(automation, AgentRunStatus.Failed, StepRun(1, AgentStepStatus.Failed));
                var resumes = new List<AutomationResumeEventData>();

                using (Subscribe<AutomationResumeEventData>(resumes.Add))
                {
                    await Should.ThrowAsync<UserFriendlyException>(() => AutomationService.ResumeAsync(run.Id));
                }

                resumes.ShouldBeEmpty();
            }
        );
    }

    [Fact]
    public async Task Paged_List_Should_Flag_Only_Resumable_Runs()
    {
        await WithUnitOfWorkAsync(
            async () =>
            {
                var (_, automation) = await CreateAutomationAsync();
                var resumable = await CreateRunAsync(automation, AgentRunStatus.Failed, StepRun(1, AgentStepStatus.Completed));
                var withoutCompletedStep = await CreateRunAsync(automation, AgentRunStatus.Failed, StepRun(1, AgentStepStatus.Failed));
                var completed = await CreateRunAsync(automation, AgentRunStatus.Completed, StepRun(1, AgentStepStatus.Completed));
                var cancelled = await CreateRunAsync(automation, AgentRunStatus.Cancelled, StepRun(1, AgentStepStatus.Completed));

                var page = await RunService.GetPagedListAsync(
                    new AgentRunListRequestDto { AutomationId = automation.Id, PageSize = 10 }
                );

                page.Items.Single(x => x.Id == resumable.Id).CanResume.ShouldBeTrue();
                page.Items.Single(x => x.Id == withoutCompletedStep.Id).CanResume.ShouldBeFalse();
                page.Items.Single(x => x.Id == completed.Id).CanResume.ShouldBeFalse();
                page.Items.Single(x => x.Id == cancelled.Id).CanResume.ShouldBeTrue();
            }
        );
    }

    private IDisposable Subscribe<TEvent>(Action<TEvent> capture) where TEvent : class =>
        ServiceProvider.GetRequiredService<IDistributedEventBus>()
            .Subscribe<TEvent>(
                eventData =>
                {
                    capture(eventData);

                    return Task.CompletedTask;
                }
            );

    private async Task<(Agent Agent, Automation Automation)> CreateAutomationAsync()
    {
        var userRepository = ServiceProvider.GetRequiredService<IRepository<IdentityUser, Guid>>();

        if (!await userRepository.AnyAsync(x => x.Id == CurrentUserId))
        {
            await userRepository.InsertAsync(new IdentityUser(CurrentUserId, $"user-{CurrentUserId:N}", $"{CurrentUserId:N}@test.local"), autoSave: true);
        }

        var node = new Node
        {
            Name = $"node-{Guid.NewGuid():N}",
            Host = "localhost",
            Config = "{}",
            MaxAgents = 10
        };

        await ServiceProvider.GetRequiredService<IRepository<Node, Guid>>().InsertAsync(node, autoSave: true);

        var agent = new Agent
        {
            Name = $"agent-{Guid.NewGuid():N}",
            Version = "latest",
            Status = AgentStatus.Stopped,
            UserId = CurrentUserId,
            NodeId = node.Id
        };

        await ServiceProvider.GetRequiredService<IRepository<Agent, Guid>>().InsertAsync(agent, autoSave: true);

        var automation = new Automation
        {
            UserId = CurrentUserId,
            Name = $"automation-{Guid.NewGuid():N}",
            Description = "Runs",
            Type = AutomationType.Manual,
            IsActive = true,
            Status = AutomationStatus.Completed,
            Steps = [new AutomationStep { Order = 1, Name = "Step 1", TargetAgentId = agent.Id }]
        };

        await Automations.InsertAsync(automation, autoSave: true);

        return (agent, automation);
    }

    private Task<AgentRun> CreateRunAsync(Automation automation, AgentRunStatus status, params AgentStepRun[] steps)
    {
        var run = new AgentRun(Guid.NewGuid())
        {
            AgentId = automation.Steps[0].TargetAgentId!.Value,
            AutomationId = automation.Id,
            AutomationName = automation.Name,
            TriggerType = automation.Type,
            TriggerEventName = "WebhookReceived",
            TriggerEventData = new Dictionary<string, string?> { ["message"] = "hello", ["user"] = "Ada" },
            TriggerParameters = new Dictionary<string, string?> { ["Name"] = "Ada" },
            StartTime = DateTime.UtcNow.AddMinutes(-1),
            EndTime = DateTime.UtcNow.AddSeconds(-30),
            Status = status
        };

        foreach (var step in steps)
        {
            step.AgentRunId = run.Id;
            run.Steps.Add(step);
        }

        return Runs.InsertAsync(run, autoSave: true);
    }

    private static AgentStepRun StepRun(
        int order,
        AgentStepStatus status,
        string? output = null,
        TimeSpan? duration = null,
        int retryCount = 0,
        bool sideEffect = false) =>
        new(Guid.NewGuid())
        {
            Order = order,
            Name = $"Step {order}",
            Status = status,
            OutputSummary = output,
            Duration = duration,
            RetryCount = retryCount,
            SideEffectCompleted = sideEffect
        };
}