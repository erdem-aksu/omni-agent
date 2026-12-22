using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.Agents;
using OmniAgent.Agents.Plugins;
using OmniAgent.EntityFrameworkCore;
using OmniAgent.Nodes;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Xunit;

namespace OmniAgent.Chats;

public class ChatControlCenterAppServiceTests : OmniAgentEntityFrameworkCoreSharedTestBase
{
    private static readonly Guid CurrentUserId = Guid.Parse("2e701e62-0953-4dd3-910b-dc6cc93ccb0d");

    private IChatAgentManagementAppService ManagementService =>
        ServiceProvider.GetRequiredService<IChatAgentManagementAppService>();

    private IAgentTaskAppService AgentTaskAppService =>
        ServiceProvider.GetRequiredService<IAgentTaskAppService>();

    private IChatPendingActionAppService PendingActionAppService =>
        ServiceProvider.GetRequiredService<IChatPendingActionAppService>();

    private IChatSessionAppService ChatSessionAppService =>
        ServiceProvider.GetRequiredService<IChatSessionAppService>();

    private async Task EnsureUserAsync(Guid userId)
    {
        var userRepository = ServiceProvider.GetRequiredService<IRepository<IdentityUser, Guid>>();

        if (!await userRepository.AnyAsync(x => x.Id == userId))
        {
            await userRepository.InsertAsync(new IdentityUser(userId, $"user-{userId:N}", $"{userId:N}@test.local"), autoSave: true);
        }
    }

    private async Task<Agent> CreateAgentAsync(string name, AgentStatus status = AgentStatus.Stopped)
    {
        await EnsureUserAsync(CurrentUserId);

        var nodeRepository = ServiceProvider.GetRequiredService<IRepository<Node, Guid>>();
        var agentRepository = ServiceProvider.GetRequiredService<IRepository<Agent, Guid>>();
        var agentPluginRepository = ServiceProvider.GetRequiredService<IRepository<AgentPlugin, Guid>>();

        var node = new Node
        {
            Name = $"node-{Guid.NewGuid():N}",
            Host = "localhost",
            Config = "{}",
            MaxAgents = 10
        };

        await nodeRepository.InsertAsync(node, autoSave: true);

        var agent = new Agent
        {
            Name = name,
            Version = "latest",
            Status = status,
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

        await agentRepository.InsertAsync(agent, autoSave: true);

        await agentPluginRepository.InsertAsync(new AgentPlugin
        {
            AgentId = agent.Id,
            PluginName = "WebChat",
            IsEnabled = true,
            Configuration = new AgentPluginConfigurationDictionary()
        }, autoSave: true);

        return agent;
    }

    [Fact]
    public async Task Management_List_And_Resolve_Should_Work_And_Reject_Ambiguous()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var suffix = Guid.NewGuid().ToString("N")[..8];
            var first = await CreateAgentAsync($"DupAgent{suffix}A");
            await CreateAgentAsync($"DupAgent{suffix}B");

            var agents = await ManagementService.ListAgentsAsync(CurrentUserId);
            agents.ShouldContain(x => x.Id == first.Id && x.WebChatEnabled);

            var resolvedId = await ManagementService.ResolveAgentIdAsync(CurrentUserId, first.Name);
            resolvedId.ShouldBe(first.Id);

            await Should.ThrowAsync<UserFriendlyException>(
                async () => await ManagementService.ResolveAgentIdAsync(CurrentUserId, $"DupAgent{suffix}"));

            await Should.ThrowAsync<UserFriendlyException>(
                async () => await ManagementService.ResolveAgentIdAsync(CurrentUserId, $"missing-{suffix}"));
        });
    }

    [Fact]
    public async Task Management_RecentLogs_OnlyErrors_Should_Filter()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var agent = await CreateAgentAsync($"log-agent-{Guid.NewGuid():N}");
            var logRepository = ServiceProvider.GetRequiredService<IRepository<AgentLog, Guid>>();

            await logRepository.InsertAsync(new AgentLog { AgentId = agent.Id, Message = "started ok" }, autoSave: true);
            await logRepository.InsertAsync(new AgentLog { AgentId = agent.Id, Message = "Error: something failed" }, autoSave: true);

            var all = await ManagementService.GetRecentLogsAsync(CurrentUserId, agent.Name, 10, onlyErrors: false);
            all.Count.ShouldBe(2);

            var errors = await ManagementService.GetRecentLogsAsync(CurrentUserId, agent.Name, 10, onlyErrors: true);
            errors.Count.ShouldBe(1);
            errors[0].Message.ShouldContain("Error");
        });
    }

    [Fact]
    public async Task Management_RecentLogs_Should_Apply_Take_And_Order_Newest_First()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var agent = await CreateAgentAsync($"take-agent-{Guid.NewGuid():N}");
            var logRepository = ServiceProvider.GetRequiredService<IRepository<AgentLog, Guid>>();

            foreach (var index in Enumerable.Range(1, 5))
            {
                await logRepository.InsertAsync(
                    new AgentLog { AgentId = agent.Id, Message = $"log {index}" },
                    autoSave: true);
            }

            var logs = await ManagementService.GetRecentLogsAsync(CurrentUserId, agent.Name, 2, onlyErrors: false);

            logs.Count.ShouldBe(2);
            logs.ShouldBe(logs.OrderByDescending(x => x.CreationTime).ToList());
        });
    }

    [Fact]
    public async Task Management_List_Should_Report_Last_Log_Per_Agent()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var first = await CreateAgentAsync($"last-log-a-{Guid.NewGuid():N}");
            var second = await CreateAgentAsync($"last-log-b-{Guid.NewGuid():N}");
            var logRepository = ServiceProvider.GetRequiredService<IRepository<AgentLog, Guid>>();

            await logRepository.InsertAsync(new AgentLog { AgentId = first.Id, Message = "first old" }, autoSave: true);
            await logRepository.InsertAsync(new AgentLog { AgentId = second.Id, Message = "second only" }, autoSave: true);

            var agents = await ManagementService.ListAgentsAsync(CurrentUserId);

            agents.Single(x => x.Id == first.Id).LastLogMessage.ShouldBe("first old");
            agents.Single(x => x.Id == second.Id).LastLogMessage.ShouldBe("second only");
        });
    }

    [Fact]
    public async Task AgentTask_Create_Complete_And_Depth_Guards()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var from = await CreateAgentAsync($"task-from-{Guid.NewGuid():N}");
            var to = await CreateAgentAsync($"task-to-{Guid.NewGuid():N}");

            var task = await AgentTaskAppService.CreateAsync(new CreateAgentTaskDto
            {
                OwnerUserId = CurrentUserId,
                FromAgentId = from.Id,
                ToAgentId = to.Id,
                TaskText = "Summarize the report"
            });

            task.Status.ShouldBe(AgentTaskStatus.Pending);
            task.CorrelationId.ShouldNotBe(Guid.Empty);

            var undelivered = await AgentTaskAppService.GetUndeliveredForAgentAsync(CurrentUserId, to.Id);
            undelivered.ShouldContain(x => x.Id == task.Id);

            await AgentTaskAppService.MarkDeliveredAsync(task.Id, CurrentUserId);
            await AgentTaskAppService.MarkRunningAsync(task.Id, CurrentUserId);
            var completed = await AgentTaskAppService.CompleteAsync(task.Id, CurrentUserId, true, "Done summary", null);

            completed.Status.ShouldBe(AgentTaskStatus.Completed);
            completed.Result.ShouldBe("Done summary");

            await Should.ThrowAsync<UserFriendlyException>(async () =>
                await AgentTaskAppService.CreateAsync(new CreateAgentTaskDto
                {
                    OwnerUserId = CurrentUserId,
                    FromAgentId = from.Id,
                    ToAgentId = from.Id,
                    TaskText = "self"
                }));

            task.Depth.ShouldBe(1);

            var current = task;
            var (sender, receiver) = (from, to);

            for (var depth = 2; depth <= AgentDelegationLimits.MaxDepth; depth++)
            {
                (sender, receiver) = (receiver, sender);
                current = await CreateChildTaskAsync(current, sender.Id, receiver.Id);

                current.Depth.ShouldBe(depth);
            }

            await Should.ThrowAsync<UserFriendlyException>(
                async () => await CreateChildTaskAsync(current, receiver.Id, sender.Id)
            );
        });
    }

    [Fact]
    public async Task AgentTask_Parent_Must_Be_A_Task_Delivered_To_The_Delegating_Agent()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var from = await CreateAgentAsync($"parent-from-{Guid.NewGuid():N}");
            var to = await CreateAgentAsync($"parent-to-{Guid.NewGuid():N}");

            var parent = await AgentTaskAppService.CreateAsync(new CreateAgentTaskDto
            {
                OwnerUserId = CurrentUserId,
                FromAgentId = from.Id,
                ToAgentId = to.Id,
                TaskText = "first"
            });

            await Should.ThrowAsync<UserFriendlyException>(
                async () => await CreateChildTaskAsync(parent, from.Id, to.Id)
            );

            await Should.ThrowAsync<EntityNotFoundException>(
                async () => await AgentTaskAppService.CreateAsync(new CreateAgentTaskDto
                {
                    OwnerUserId = Guid.NewGuid(),
                    FromAgentId = to.Id,
                    ToAgentId = from.Id,
                    ParentTaskId = parent.Id,
                    TaskText = "someone else's chain"
                })
            );
        });
    }

    private Task<AgentTaskDto> CreateChildTaskAsync(AgentTaskDto parent, Guid fromAgentId, Guid toAgentId) =>
        AgentTaskAppService.CreateAsync(new CreateAgentTaskDto
        {
            OwnerUserId = CurrentUserId,
            FromAgentId = fromAgentId,
            ToAgentId = toAgentId,
            ParentTaskId = parent.Id,
            TaskText = "follow-up"
        });

    [Fact]
    public async Task AgentTask_Lists_Should_Resolve_Agent_Names_And_Limit_Session_Tasks()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var from = await CreateAgentAsync($"list-from-{Guid.NewGuid():N}");
            var to = await CreateAgentAsync($"list-to-{Guid.NewGuid():N}");
            var taskRepository = ServiceProvider.GetRequiredService<IRepository<AgentTask, Guid>>();
            var sessionId = Guid.NewGuid();
            var baseTime = DateTime.UtcNow.AddHours(-1);

            for (var index = 0; index < 55; index++)
            {
                var task = await taskRepository.InsertAsync(
                    new AgentTask(Guid.NewGuid())
                    {
                        OwnerUserId = CurrentUserId,
                        FromAgentId = from.Id,
                        ToAgentId = to.Id,
                        ChatSessionId = sessionId,
                        CorrelationId = Guid.NewGuid(),
                        EventName = "AgentTaskReceived",
                        TaskText = $"task-{index:00}",
                        Status = AgentTaskStatus.Pending
                    },
                    autoSave: true
                );

                task.CreationTime = baseTime.AddMinutes(index);
                await taskRepository.UpdateAsync(task, autoSave: true);
            }

            var bySession = await AgentTaskAppService.ListBySessionAsync(CurrentUserId, sessionId);

            bySession.Count.ShouldBe(50);
            bySession.First().TaskText.ShouldBe("task-54");
            bySession.Last().TaskText.ShouldBe("task-05");
            bySession.ShouldAllBe(x => x.FromAgentName == from.Name && x.ToAgentName == to.Name);

            var undelivered = await AgentTaskAppService.GetUndeliveredForAgentAsync(CurrentUserId, to.Id);

            undelivered.Count.ShouldBe(55);
            undelivered.First().TaskText.ShouldBe("task-00");
            undelivered.ShouldAllBe(x => x.FromAgentName == from.Name && x.ToAgentName == to.Name);
        });
    }

    [Fact]
    public async Task AgentTask_Should_Stay_Readable_After_Its_Sender_Is_Deleted()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var from = await CreateAgentAsync($"gone-from-{Guid.NewGuid():N}");
            var to = await CreateAgentAsync($"gone-to-{Guid.NewGuid():N}");
            var sessionId = Guid.NewGuid();
            var created = await AgentTaskAppService.CreateAsync(new CreateAgentTaskDto
            {
                OwnerUserId = CurrentUserId,
                FromAgentId = from.Id,
                ToAgentId = to.Id,
                ChatSessionId = sessionId,
                TaskText = "orphaned"
            });

            await ServiceProvider.GetRequiredService<IRepository<Agent, Guid>>().DeleteAsync(from.Id, autoSave: true);

            var bySession = await AgentTaskAppService.ListBySessionAsync(CurrentUserId, sessionId);
            var completed = await AgentTaskAppService.CompleteAsync(created.Id, CurrentUserId, true, "done", null);

            bySession.ShouldHaveSingleItem().ToAgentName.ShouldBe(to.Name);
            completed.Status.ShouldBe(AgentTaskStatus.Completed);
        });
    }

    [Fact]
    public async Task PendingAction_Create_Cancel_And_Failed_Execute()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var agent = await CreateAgentAsync($"pending-agent-{Guid.NewGuid():N}");
            var session = await ChatSessionAppService.CreateAsync(new CreateChatSessionDto { AgentId = agent.Id });

            var action = await PendingActionAppService.CreateAsync(CurrentUserId, new CreateChatPendingActionDto
            {
                ChatSessionId = session.Id,
                RequestedByAgentId = agent.Id,
                ActionType = ChatPendingActionTypes.StartAgent,
                Title = "Start the agent",
                ParametersJson = JsonSerializer.Serialize(new { agentId = Guid.NewGuid() })
            });

            action.Status.ShouldBe(ChatPendingActionStatus.Pending);

            var bySession = await PendingActionAppService.GetBySessionAsync(CurrentUserId, session.Id);
            bySession.ShouldContain(x => x.Id == action.Id);

            var cancelled = await PendingActionAppService.CancelAsync(CurrentUserId, action.Id);
            cancelled.Status.ShouldBe(ChatPendingActionStatus.Cancelled);

            var second = await PendingActionAppService.CreateAsync(CurrentUserId, new CreateChatPendingActionDto
            {
                ChatSessionId = session.Id,
                RequestedByAgentId = agent.Id,
                ActionType = ChatPendingActionTypes.StartAgent,
                Title = "Start missing agent",
                ParametersJson = JsonSerializer.Serialize(new { agentId = Guid.NewGuid() })
            });

            var executed = await PendingActionAppService.ExecuteAsync(CurrentUserId, second.Id);
            executed.Status.ShouldBe(ChatPendingActionStatus.Failed);
            executed.ErrorMessage.ShouldNotBeNullOrWhiteSpace();
        });
    }

    [Fact]
    public async Task PendingAction_CreateAutomation_With_Steps_Should_Add_Automation()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var agent = await CreateAgentAsync($"automation-agent-{Guid.NewGuid():N}");
            var session = await ChatSessionAppService.CreateAsync(new CreateChatSessionDto { AgentId = agent.Id });

            var parameters = new
            {
                agentId = agent.Id,
                name = "Created via chat",
                description = "Do a thing every morning",
                automationType = "Manual",
                steps = new[]
                {
                    new
                    {
                        order = 1,
                        name = "Step one",
                        description = "Say hello",
                        executionType = "AIAssisted",
                        parameters = Array.Empty<object>(),
                        dependencies = Array.Empty<int>()
                    }
                }
            };

            var action = await PendingActionAppService.CreateAsync(CurrentUserId, new CreateChatPendingActionDto
            {
                ChatSessionId = session.Id,
                RequestedByAgentId = agent.Id,
                ActionType = ChatPendingActionTypes.CreateAutomation,
                Title = "Create automation",
                ParametersJson = JsonSerializer.Serialize(parameters)
            });

            var executed = await PendingActionAppService.ExecuteAsync(CurrentUserId, action.Id);

            executed.ErrorMessage.ShouldBeNull();
            executed.Status.ShouldBe(ChatPendingActionStatus.Executed);

            var automations = await ManagementService.ListAutomationsAsync(CurrentUserId, agent.Name);
            automations.ShouldContain(x => x.Name == "Created via chat" && x.StepCount == 1);
        });
    }

    [Fact]
    public async Task PendingAction_UpdateAutomation_Should_Change_Fields_And_Replace_Steps()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var agent = await CreateAgentAsync($"update-automation-agent-{Guid.NewGuid():N}");
            var session = await ChatSessionAppService.CreateAsync(new CreateChatSessionDto { AgentId = agent.Id });
            await CreateAutomationActionAsync(session.Id, agent.Id, "Automation to update", stepsCount: 2);
            var automation = (await ManagementService.ListAutomationsAsync(CurrentUserId, agent.Name))
                .Single(x => x.Name == "Automation to update");

            var action = await PendingActionAppService.CreateAsync(CurrentUserId, new CreateChatPendingActionDto
            {
                ChatSessionId = session.Id,
                RequestedByAgentId = agent.Id,
                ActionType = ChatPendingActionTypes.UpdateAutomation,
                Title = "Update automation",
                ParametersJson = JsonSerializer.Serialize(new
                {
                    automationId = automation.Id,
                    name = "Updated via chat",
                    description = "Updated description",
                    isActive = false,
                    steps = new[]
                    {
                        new
                        {
                            order = 1,
                            name = "Replaced step",
                            description = "Only step left",
                            executionType = "AIAssisted",
                            parameters = Array.Empty<object>(),
                            dependencies = Array.Empty<int>()
                        }
                    }
                })
            });

            var executed = await PendingActionAppService.ExecuteAsync(CurrentUserId, action.Id);

            executed.ErrorMessage.ShouldBeNull();
            executed.Status.ShouldBe(ChatPendingActionStatus.Executed);

            var updated = (await ManagementService.ListAutomationsAsync(CurrentUserId, agent.Name))
                .Single(x => x.Id == automation.Id);
            updated.Name.ShouldBe("Updated via chat");
            updated.IsActive.ShouldBeFalse();
            updated.StepCount.ShouldBe(1);
        });
    }

    [Fact]
    public async Task PendingAction_DeleteAutomation_Should_Remove_Automation()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var agent = await CreateAgentAsync($"delete-automation-agent-{Guid.NewGuid():N}");
            var session = await ChatSessionAppService.CreateAsync(new CreateChatSessionDto { AgentId = agent.Id });
            await CreateAutomationActionAsync(session.Id, agent.Id, "Automation to delete", stepsCount: 1);
            var automation = (await ManagementService.ListAutomationsAsync(CurrentUserId, agent.Name))
                .Single(x => x.Name == "Automation to delete");

            var action = await PendingActionAppService.CreateAsync(CurrentUserId, new CreateChatPendingActionDto
            {
                ChatSessionId = session.Id,
                RequestedByAgentId = agent.Id,
                ActionType = ChatPendingActionTypes.DeleteAutomation,
                Title = "Delete automation",
                ParametersJson = JsonSerializer.Serialize(new { automationId = automation.Id })
            });

            var executed = await PendingActionAppService.ExecuteAsync(CurrentUserId, action.Id);

            executed.ErrorMessage.ShouldBeNull();
            executed.Status.ShouldBe(ChatPendingActionStatus.Executed);

            var automations = await ManagementService.ListAutomationsAsync(CurrentUserId, agent.Name);
            automations.ShouldNotContain(x => x.Id == automation.Id);
        });
    }

    private async Task<ChatPendingActionDto> CreateAutomationActionAsync(Guid sessionId, Guid agentId, string name, int stepsCount)
    {
        var steps = Enumerable.Range(1, stepsCount)
            .Select(
                order => new
                {
                    order,
                    name = $"Step {order}",
                    description = $"Description {order}",
                    executionType = "AIAssisted",
                    parameters = Array.Empty<object>(),
                    dependencies = Array.Empty<int>()
                }
            )
            .ToArray();

        var action = await PendingActionAppService.CreateAsync(CurrentUserId, new CreateChatPendingActionDto
        {
            ChatSessionId = sessionId,
            RequestedByAgentId = agentId,
            ActionType = ChatPendingActionTypes.CreateAutomation,
            Title = "Create automation",
            ParametersJson = JsonSerializer.Serialize(new
            {
                agentId,
                name,
                description = name,
                automationType = "Manual",
                steps
            })
        });

        var executed = await PendingActionAppService.ExecuteAsync(CurrentUserId, action.Id);
        executed.Status.ShouldBe(ChatPendingActionStatus.Executed);

        return executed;
    }
}