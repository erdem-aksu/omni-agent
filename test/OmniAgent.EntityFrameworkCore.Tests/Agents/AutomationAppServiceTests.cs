using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using OmniAgent.Data;
using OmniAgent.EntityFrameworkCore;
using OmniAgent.Localization;
using OmniAgent.Nodes;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Identity;
using Xunit;

namespace OmniAgent.Agents;

[Collection(OmniAgentTestConsts.CollectionDefinitionName)]
public class AutomationAppServiceTests : OmniAgentEntityFrameworkCoreTestBase
{
    private static readonly Guid CurrentUserId = Guid.Parse("2e701e62-0953-4dd3-910b-dc6cc93ccb0d");

    private IAutomationAppService AutomationService => ServiceProvider.GetRequiredService<IAutomationAppService>();

    private async Task<Agent> CreateAgentAsync()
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
            NodeId = node.Id,
            ModelConfig = new AgentModelConfig
            {
                Type = AgentModelProviderIds.OpenAI,
                Model = "gpt-test",
                MaxInputTokens = 128000,
                MaxOutputTokens = 8192,
                Temperature = 1,
                TopP = 1
            }
        };

        await ServiceProvider.GetRequiredService<IRepository<Agent, Guid>>().InsertAsync(agent, autoSave: true);

        return agent;
    }

    private static AutomationSaveDto NewSaveDto(Guid agentId, string name) => new()
    {
        Automation = new AutomationUpsertDto
        {
            Name = name,
            Description = "Does something useful.",
            Type = AutomationType.Manual,
            Priority = AutomationPriority.Normal,
            Status = AutomationStatus.Pending,
            StepMode = StepExecutionMode.Sequential,
            IsActive = true,
            MaxRetries = 3,
            Steps =
            [
                new AutomationStepUpsertDto
                {
                    Order = 1,
                    TargetAgentId = agentId,
                    Name = "Say hello",
                    Description = "Greet the user.",
                    ExecutionType = AutomationStepExecutionType.AIAssisted
                }
            ]
        }
    };

    [Fact]
    public async Task Save_Should_Create_And_Update_Automation_And_Round_Trip_Steps()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var agent = await CreateAgentAsync();

            var created = await AutomationService.SaveAsync(NewSaveDto(agent.Id, "Daily hello"));

            created.Automation.Id.ShouldNotBeNull();
            created.IsSystem.ShouldBeFalse();

            var loaded = await AutomationService.GetForEditAsync(created.Automation.Id!.Value);
            loaded.Automation.Name.ShouldBe("Daily hello");
            loaded.Automation.Steps.Count.ShouldBe(1);
            loaded.Automation.Steps[0].Name.ShouldBe("Say hello");

            loaded.Automation.Name = "Daily hello v2";
            loaded.Automation.Steps.Add(
                new AutomationStepUpsertDto
                {
                    Order = 2,
                    TargetAgentId = agent.Id,
                    Name = "Say goodbye",
                    Description = "Wave.",
                    ExecutionType = AutomationStepExecutionType.AIAssisted
                }
            );

            var updated = await AutomationService.SaveAsync(
                new AutomationSaveDto { Automation = loaded.Automation }
            );

            updated.Automation.Id.ShouldBe(created.Automation.Id);
            updated.Automation.Name.ShouldBe("Daily hello v2");
            updated.Automation.Steps.Select(x => x.Name).ShouldBe(["Say hello", "Say goodbye"]);
        });
    }

    [Fact]
    public async Task Plan_Awaiting_Approval_Should_Block_Manual_Trigger_Until_Approved()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var agent = await CreateAgentAsync();
            var automationRepository = ServiceProvider.GetRequiredService<IRepository<Automation, Guid>>();
            var id = (await AutomationService.SaveAsync(NewSaveDto(agent.Id, "Drafted"))).Automation.Id!.Value;
            var automation = await automationRepository.GetAsync(id);
            automation.Status = AutomationStatus.AwaitingPlanApproval;
            await automationRepository.UpdateAsync(automation, autoSave: true);

            await Should.ThrowAsync<UserFriendlyException>(
                async () => await AutomationService.TriggerManualAutomationAsync(new TriggerManualAutomationRequestDto { AutomationId = id })
            );
            (await automationRepository.GetAsync(id)).Status.ShouldBe(AutomationStatus.AwaitingPlanApproval);

            await AutomationService.ApprovePlanAsync(id);

            (await automationRepository.GetAsync(id)).Status.ShouldBe(AutomationStatus.Pending);
        });
    }

    [Fact]
    public async Task Manual_Trigger_Should_Create_One_Server_Run_With_The_Rendered_Parameters()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var agent = await CreateAgentAsync();
            var runRepository = ServiceProvider.GetRequiredService<IRepository<AutomationRun, Guid>>();
            var id = (await AutomationService.SaveAsync(NewSaveDto(agent.Id, "Manual"))).Automation.Id!.Value;

            await AutomationService.TriggerManualAutomationAsync(
                new TriggerManualAutomationRequestDto
                {
                    AutomationId = id,
                    Parameters = [new NameValueDto("UserName", "bob")]
                }
            );

            var run = (await runRepository.AsyncExecuter.ToListAsync(
                (await runRepository.WithDetailsAsync(x => x.Steps)).Where(x => x.AutomationId == id)
            )).Single();
            run.TriggerType.ShouldBe(AutomationType.Manual);
            run.TriggerParameters.ShouldBe(new System.Collections.Generic.Dictionary<string, string?> { ["UserName"] = "bob" });
            run.Steps.ShouldHaveSingleItem().TargetAgentId.ShouldBe(agent.Id);
            run.Status.ShouldBe(AutomationRunStatus.Pending);
        });
    }

    [Fact]
    public async Task Manual_Trigger_Should_Reject_An_Automation_Without_Steps()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var automationRepository = ServiceProvider.GetRequiredService<IRepository<Automation, Guid>>();
            var localizer = ServiceProvider.GetRequiredService<IStringLocalizer<OmniAgentResource>>();
            var automation = await automationRepository.InsertAsync(
                new Automation(Guid.NewGuid())
                {
                    UserId = CurrentUserId,
                    Name = "Empty",
                    Description = "Has no steps.",
                    Type = AutomationType.Manual,
                    IsActive = true
                },
                autoSave: true
            );

            var exception = await Should.ThrowAsync<UserFriendlyException>(
                async () => await AutomationService.TriggerManualAutomationAsync(
                    new TriggerManualAutomationRequestDto { AutomationId = automation.Id }
                )
            );

            exception.Message.ShouldBe(localizer["AutomationHasNoSteps"]);
        });
    }

    [Fact]
    public async Task Manual_Trigger_Should_Reject_A_Step_Without_A_Target_Agent()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var automationRepository = ServiceProvider.GetRequiredService<IRepository<Automation, Guid>>();
            var localizer = ServiceProvider.GetRequiredService<IStringLocalizer<OmniAgentResource>>();
            var automation = await automationRepository.InsertAsync(
                new Automation(Guid.NewGuid())
                {
                    UserId = CurrentUserId,
                    Name = "No target",
                    Description = "Has a step without a target.",
                    Type = AutomationType.Manual,
                    IsActive = true,
                    Steps = [new AutomationStep { Order = 1, Name = "No target" }]
                },
                autoSave: true
            );

            var exception = await Should.ThrowAsync<UserFriendlyException>(
                async () => await AutomationService.TriggerManualAutomationAsync(
                    new TriggerManualAutomationRequestDto { AutomationId = automation.Id }
                )
            );

            exception.Message.ShouldBe(localizer["AutomationHasNoTargetAgent"]);
        });
    }

    [Fact]
    public async Task GetRuns_Should_List_The_Server_Runs_Of_An_Automation_With_Their_Steps()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var agent = await CreateAgentAsync();
            var id = (await AutomationService.SaveAsync(NewSaveDto(agent.Id, "Manual"))).Automation.Id!.Value;

            await AutomationService.TriggerManualAutomationAsync(new TriggerManualAutomationRequestDto { AutomationId = id });

            var runs = await AutomationService.GetRunsAsync(new AutomationRunListRequestDto { AutomationId = id });

            runs.TotalCount.ShouldBe(1);
            var run = runs.Items.ShouldHaveSingleItem();
            run.AutomationId.ShouldBe(id);
            run.TriggerType.ShouldBe(AutomationType.Manual);
            run.Steps.ShouldHaveSingleItem().TargetAgentId.ShouldBe(agent.Id);
        });
    }

    [Fact]
    public async Task Rerun_Should_Start_A_New_Run_From_The_Server_Run()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var agent = await CreateAgentAsync();
            var id = (await AutomationService.SaveAsync(NewSaveDto(agent.Id, "Manual"))).Automation.Id!.Value;
            await AutomationService.TriggerManualAutomationAsync(new TriggerManualAutomationRequestDto { AutomationId = id });

            var first = (await AutomationService.GetRunsAsync(new AutomationRunListRequestDto { AutomationId = id })).Items.Single();

            await AutomationService.RerunAsync(first.Id);

            (await AutomationService.GetRunsAsync(new AutomationRunListRequestDto { AutomationId = id })).TotalCount.ShouldBe(2);
        });
    }

    [Fact]
    public async Task CancelRun_Should_Request_Cancellation_Of_The_Server_Run()
    {
        var requested = new List<AutomationRunCancelEventData>();

        await WithUnitOfWorkAsync(async () =>
        {
            var agent = await CreateAgentAsync();
            var id = (await AutomationService.SaveAsync(NewSaveDto(agent.Id, "Manual"))).Automation.Id!.Value;
            await AutomationService.TriggerManualAutomationAsync(new TriggerManualAutomationRequestDto { AutomationId = id });

            var runId = (await AutomationService.GetRunsAsync(new AutomationRunListRequestDto { AutomationId = id })).Items.Single().Id;

            using (Subscribe<AutomationRunCancelEventData>(requested.Add))
            {
                await AutomationService.CancelRunAsync(runId);
            }

            requested.ShouldHaveSingleItem().AutomationRunId.ShouldBe(runId);
        });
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

    [Fact]
    public async Task Resume_Should_Start_A_Child_Run_With_The_Completed_Steps()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var agent = await CreateAgentAsync();
            var id = (await AutomationService.SaveAsync(NewSaveDto(agent.Id, "Manual"))).Automation.Id!.Value;
            await AutomationService.TriggerManualAutomationAsync(new TriggerManualAutomationRequestDto { AutomationId = id });

            var first = (await AutomationService.GetRunsAsync(new AutomationRunListRequestDto { AutomationId = id })).Items.Single();

            var runRepository = ServiceProvider.GetRequiredService<IRepository<AutomationRun, Guid>>();
            var stored = await runRepository.GetAsync(first.Id);
            stored.Status = AutomationRunStatus.Failed;
            await runRepository.UpdateAsync(stored, autoSave: true);

            var stepRepository = ServiceProvider.GetRequiredService<IRepository<AutomationStepRun, Guid>>();
            var step = await stepRepository.GetAsync(x => x.AutomationRunId == first.Id);
            step.Status = AutomationStepStatus.Completed;
            step.Result = "done";
            await stepRepository.UpdateAsync(step, autoSave: true);

            await AutomationService.ResumeAsync(first.Id);

            var runs = await AutomationService.GetRunsAsync(new AutomationRunListRequestDto { AutomationId = id });
            runs.TotalCount.ShouldBe(2);
            runs.Items.Single(x => x.Id != first.Id).ParentRunId.ShouldBe(first.Id);
        });
    }

    [Fact]
    public async Task Rerun_Should_Report_A_Deleted_Target_Agent_And_Keep_The_Automation_Status()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var agent = await CreateAgentAsync();
            var automationRepository = ServiceProvider.GetRequiredService<IRepository<Automation, Guid>>();
            var runRepository = ServiceProvider.GetRequiredService<IRepository<AutomationRun, Guid>>();
            var localizer = ServiceProvider.GetRequiredService<IStringLocalizer<OmniAgentResource>>();
            var id = (await AutomationService.SaveAsync(NewSaveDto(agent.Id, "Manual"))).Automation.Id!.Value;
            await AutomationService.TriggerManualAutomationAsync(new TriggerManualAutomationRequestDto { AutomationId = id });

            var first = (await AutomationService.GetRunsAsync(new AutomationRunListRequestDto { AutomationId = id })).Items.Single();
            var automation = await automationRepository.GetAsync(id);
            automation.Status = AutomationStatus.Completed;
            await automationRepository.UpdateAsync(automation, autoSave: true);

            await ServiceProvider.GetRequiredService<IRepository<Agent, Guid>>().DeleteAsync(agent, autoSave: true);

            var exception = await Should.ThrowAsync<UserFriendlyException>(
                async () => await AutomationService.RerunAsync(first.Id)
            );

            exception.Message.ShouldBe(localizer["AutomationTargetAgentNotFound"]);
            (await automationRepository.GetAsync(id)).Status.ShouldBe(AutomationStatus.Completed);
            (await runRepository.CountAsync(x => x.AutomationId == id)).ShouldBe(1);
        });
    }

    [Fact]
    public async Task Resume_Should_Report_A_Deleted_Target_Agent_And_Keep_The_Automation_Status()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var agent = await CreateAgentAsync();
            var automationRepository = ServiceProvider.GetRequiredService<IRepository<Automation, Guid>>();
            var runRepository = ServiceProvider.GetRequiredService<IRepository<AutomationRun, Guid>>();
            var localizer = ServiceProvider.GetRequiredService<IStringLocalizer<OmniAgentResource>>();
            var id = (await AutomationService.SaveAsync(NewSaveDto(agent.Id, "Manual"))).Automation.Id!.Value;
            await AutomationService.TriggerManualAutomationAsync(new TriggerManualAutomationRequestDto { AutomationId = id });

            var first = (await AutomationService.GetRunsAsync(new AutomationRunListRequestDto { AutomationId = id })).Items.Single();
            var stored = await runRepository.GetAsync(first.Id);
            stored.Status = AutomationRunStatus.Failed;
            await runRepository.UpdateAsync(stored, autoSave: true);

            var stepRepository = ServiceProvider.GetRequiredService<IRepository<AutomationStepRun, Guid>>();
            var step = await stepRepository.GetAsync(x => x.AutomationRunId == first.Id);
            step.Status = AutomationStepStatus.Completed;
            step.Result = "done";
            await stepRepository.UpdateAsync(step, autoSave: true);

            var automation = await automationRepository.GetAsync(id);
            automation.Status = AutomationStatus.Completed;
            await automationRepository.UpdateAsync(automation, autoSave: true);

            await ServiceProvider.GetRequiredService<IRepository<Agent, Guid>>().DeleteAsync(agent, autoSave: true);

            var exception = await Should.ThrowAsync<UserFriendlyException>(
                async () => await AutomationService.ResumeAsync(first.Id)
            );

            exception.Message.ShouldBe(localizer["AutomationTargetAgentNotFound"]);
            (await automationRepository.GetAsync(id)).Status.ShouldBe(AutomationStatus.Completed);
            (await runRepository.CountAsync(x => x.AutomationId == id)).ShouldBe(1);
        });
    }

    [Fact]
    public async Task Delete_Should_Remove_Automation_But_Reject_System_Automation()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var agent = await CreateAgentAsync();
            var automationRepository = ServiceProvider.GetRequiredService<IRepository<Automation, Guid>>();

            var normal = (await AutomationService.SaveAsync(NewSaveDto(agent.Id, "Removable"))).Automation.Id!.Value;

            var system = new Automation
            {
                UserId = CurrentUserId,
                Name = "Chat",
                Description = "Replies to chat.",
                Type = AutomationType.EventTriggered,
                TriggerEventName = "ChatMessageReceived",
                IsSystem = true,
                Steps = [new AutomationStep { Order = 1, Name = "Reply", TargetAgentId = agent.Id }]
            };
            await automationRepository.InsertAsync(system, autoSave: true);

            await Should.ThrowAsync<UserFriendlyException>(async () => await AutomationService.DeleteAsync(system.Id));
            (await automationRepository.AnyAsync(x => x.Id == system.Id)).ShouldBeTrue();

            await AutomationService.DeleteAsync(normal);
            (await automationRepository.AnyAsync(x => x.Id == normal)).ShouldBeFalse();
        });
    }

    [Fact]
    public async Task GetList_Should_Hide_System_Automations_Unless_Requested()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var agent = await CreateAgentAsync();
            var automationRepository = ServiceProvider.GetRequiredService<IRepository<Automation, Guid>>();

            await AutomationService.SaveAsync(NewSaveDto(agent.Id, "Visible"));
            await automationRepository.InsertAsync(
                new Automation
                {
                    UserId = CurrentUserId,
                    Name = "Chat",
                    Description = "Replies to chat.",
                    Type = AutomationType.EventTriggered,
                    TriggerEventName = "ChatMessageReceived",
                    IsSystem = true,
                    Steps = [new AutomationStep { Order = 1, Name = "Reply", TargetAgentId = agent.Id }]
                },
                autoSave: true
            );

            var visible = (await AutomationService.GetPagedListAsync(new AutomationListRequestDto { TargetAgentId = agent.Id })).Items;
            visible.Select(x => x.Name).ShouldBe(["Visible"]);
            visible[0].TargetAgents.ShouldHaveSingleItem().Id.ShouldBe(agent.Id);
            visible[0].StepCount.ShouldBe(1);

            var all = await AutomationService.GetPagedListAsync(new AutomationListRequestDto { TargetAgentId = agent.Id, IncludeSystem = true });
            all.TotalCount.ShouldBe(2);
            all.Items.ShouldContain(x => x.IsSystem && x.Name == "Chat");
        });
    }

    [Fact]
    public async Task GetTargetAgentSelectList_Should_Search_Page_And_Count()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var first = await CreateAgentAsync();
            var second = await CreateAgentAsync();

            await AutomationService.SaveAsync(NewSaveDto(first.Id, "One"));
            await AutomationService.SaveAsync(NewSaveDto(first.Id, "Two"));
            await AutomationService.SaveAsync(NewSaveDto(second.Id, "Three"));

            var all = await AutomationService.GetTargetAgentSelectListAsync(new GridPagedResultRequestDto());
            all.Data.Select(x => x.Value).ShouldBe([first.Id, second.Id], ignoreOrder: true);

            var paged = await AutomationService.GetTargetAgentSelectListAsync(new GridPagedResultRequestDto { Skip = 0, Top = 1 });
            paged.Total.ShouldBe(2);
            paged.Data.Count.ShouldBe(1);

            var searched = await AutomationService.GetTargetAgentSelectListAsync(
                new GridPagedResultRequestDto
                {
                    Filters =
                    [
                        new GridPagedResultRequestDto.GridFilterDescriptor
                        {
                            Property = "Name",
                            FilterOperator = GridPagedResultRequestDto.GridFilterOperator.ContainsIgnoreCase,
                            FilterValue = second.Name.ToUpper()
                        }
                    ]
                }
            );
            searched.Data.ShouldHaveSingleItem().Value.ShouldBe(second.Id);

            var paused = await AutomationService.GetPagedListAsync(new AutomationListRequestDto { TargetAgentId = first.Id, IsActive = false });
            paused.TotalCount.ShouldBe(0);
            paused.ActiveCount.ShouldBe(2);
            paused.PausedCount.ShouldBe(0);
        });
    }

    [Fact]
    public async Task GetGridPagedList_Should_Return_Status_Counts_And_Owner_Select_List()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var agent = await CreateAgentAsync();
            var agentService = ServiceProvider.GetRequiredService<IAgentAppService>();

            var running = await agentService.GetGridPagedListAsync(
                new AgentGridPagedResultRequestDto { Search = agent.Name, Status = AgentStatus.Running }
            );
            running.Total.ShouldBe(0);
            running.StatusCounts.ShouldContainKeyAndValue(AgentStatus.Stopped, 1);

            var users = await agentService.GetUserSelectListAsync(
                new GridPagedResultRequestDto
                {
                    Filters =
                    [
                        new GridPagedResultRequestDto.GridFilterDescriptor
                        {
                            Property = "Name",
                            FilterOperator = GridPagedResultRequestDto.GridFilterOperator.ContainsIgnoreCase,
                            FilterValue = CurrentUserId.ToString("N").ToUpper()
                        }
                    ]
                }
            );
            users.Data.ShouldHaveSingleItem().Value.ShouldBe(CurrentUserId);
        });
    }
    [Fact]
    public async Task GetNodePagedList_Should_Filter_By_Tag_And_Return_Status_Counts()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var nodeRepository = ServiceProvider.GetRequiredService<IRepository<Node, Guid>>();

            await nodeRepository.InsertAsync(
                new Node { Name = $"node-{Guid.NewGuid():N}", Host = "localhost", Config = "{}", MaxAgents = 1, Tags = ["gpu", "eu"] },
                autoSave: true
            );
            await nodeRepository.InsertAsync(
                new Node { Name = $"node-{Guid.NewGuid():N}", Host = "localhost", Config = "{}", MaxAgents = 1, Tags = ["gpu", "us"] },
                autoSave: true
            );

            var nodeService = ServiceProvider.GetRequiredService<INodeAppService>();

            var tagged = await nodeService.GetPagedListAsync(new NodeListRequestDto { Tag = "us", Status = NodeStatusFilter.Online });
            tagged.TotalCount.ShouldBe(0);
            tagged.OfflineCount.ShouldBe(1);
            tagged.OnlineCount.ShouldBe(0);
            tagged.DisabledCount.ShouldBe(0);
        });
    }
}