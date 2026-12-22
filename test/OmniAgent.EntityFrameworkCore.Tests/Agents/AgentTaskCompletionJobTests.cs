using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.Agents.Jobs;
using Shouldly;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.EventBus.Distributed;
using Xunit;

namespace OmniAgent.Agents;

public class AgentTaskCompletionJobTests : AutomationRunTestBase
{
    private IRepository<AgentTask, Guid> Tasks => ServiceProvider.GetRequiredService<IRepository<AgentTask, Guid>>();

    [Fact]
    public async Task Job_should_complete_the_task_with_the_run_result_and_notify_the_chat_once()
    {
        var messages = new List<AgentChatCommandEto>();
        var (task, runId) = await StartTaskRunAsync();

        await DispatchOnceAsync();

        (await GetRunAsync(runId)).AgentTaskId.ShouldBe(task.Id);

        using (Subscribe<AgentChatCommandEto>(messages.Add))
        {
            await RunJobAsync();
            await RunJobAsync();
        }

        var stored = await GetTaskAsync(task.Id);
        stored.Status.ShouldBe(AgentTaskStatus.Completed);
        stored.Result.ShouldBe("done");
        stored.CompletedAt.ShouldNotBeNull();

        var message = messages.ShouldHaveSingleItem();
        message.Type.ShouldBe(AgentChatCommandType.SendSessionMessage);
        message.AgentId.ShouldBe(task.FromAgentId);
        message.SessionId.ShouldBe(task.ChatSessionId!.Value);
        message.Message.ShouldNotBeNull().ShouldContain("done");
    }

    [Fact]
    public async Task Job_should_fail_the_task_with_the_run_error()
    {
        Dispatcher.Handler = _ => Task.FromResult(Failed("boom"));

        var messages = new List<AgentChatCommandEto>();
        var (task, _) = await StartTaskRunAsync();

        await DispatchOnceAsync();

        using (Subscribe<AgentChatCommandEto>(messages.Add))
        {
            await RunJobAsync();
        }

        var stored = await GetTaskAsync(task.Id);
        stored.Status.ShouldBe(AgentTaskStatus.Failed);
        stored.ErrorMessage.ShouldBe("boom");
        messages.ShouldHaveSingleItem().Message.ShouldNotBeNull().ShouldContain("boom");
    }

    [Fact]
    public async Task Job_should_leave_the_task_while_a_linked_run_is_still_active()
    {
        var messages = new List<AgentChatCommandEto>();
        var (task, _) = await StartTaskRunAsync();

        using (Subscribe<AgentChatCommandEto>(messages.Add))
        {
            await RunJobAsync();
        }

        (await GetTaskAsync(task.Id)).Status.ShouldBe(AgentTaskStatus.Running);
        messages.ShouldBeEmpty();
    }

    [Fact]
    public async Task Job_should_fail_a_task_whose_run_never_started()
    {
        var agents = await CreateAgentsAsync(2);
        var task = await InsertTaskAsync(agents[0].Id, agents[1].Id, DateTime.UtcNow.AddHours(-1));

        await RunJobAsync();

        var stored = await GetTaskAsync(task.Id);
        stored.Status.ShouldBe(AgentTaskStatus.Failed);
        stored.ErrorMessage.ShouldNotBeNull();
    }

    [Fact]
    public async Task Job_should_complete_every_finished_task_in_one_pass_and_leave_the_active_one()
    {
        var messages = new List<AgentChatCommandEto>();
        var (first, _) = await StartTaskRunAsync();
        var (second, _) = await StartTaskRunAsync();

        await DispatchOnceAsync();

        var agents = await CreateAgentsAsync(2);
        var unstarted = await InsertTaskAsync(agents[0].Id, agents[1].Id, DateTime.UtcNow);

        using (Subscribe<AgentChatCommandEto>(messages.Add))
        {
            await RunJobAsync();
        }

        (await GetTaskAsync(first.Id)).Status.ShouldBe(AgentTaskStatus.Completed);
        (await GetTaskAsync(second.Id)).Status.ShouldBe(AgentTaskStatus.Completed);
        (await GetTaskAsync(unstarted.Id)).Status.ShouldBe(AgentTaskStatus.Running);
        messages.Count.ShouldBe(2);
    }

    private async Task<(AgentTask Task, Guid RunId)> StartTaskRunAsync()
    {
        var agents = await CreateAgentsAsync(2);
        var automation = await CreateAutomationAsync(agents[1].Id, null, null, Step(1));
        var task = await InsertTaskAsync(agents[0].Id, agents[1].Id, DateTime.UtcNow);

        var run = await WithUnitOfWorkAsync(
            () => ServiceProvider.GetRequiredService<IAutomationRunStarter>()
                .StartAsync(
                    new AutomationRunStartInput
                    {
                        Automation = automation,
                        TriggerType = AutomationType.EventTriggered,
                        AgentTaskId = task.Id
                    }
                )
        );

        return (task, run!.Id);
    }

    private Task<AgentTask> InsertTaskAsync(Guid fromAgentId, Guid toAgentId, DateTime deliveredAt) =>
        WithUnitOfWorkAsync(
            async () =>
            {
                var task = new AgentTask(Guid.NewGuid())
                {
                    OwnerUserId = CurrentUserId,
                    FromAgentId = fromAgentId,
                    ToAgentId = toAgentId,
                    ChatSessionId = Guid.NewGuid(),
                    CorrelationId = Guid.NewGuid(),
                    EventName = "AgentTaskReceived",
                    TaskText = "Summarize the report",
                    Status = AgentTaskStatus.Running,
                    DeliveredAt = deliveredAt
                };

                await Tasks.InsertAsync(task, autoSave: true);

                return task;
            }
        );

    private Task<AgentTask> GetTaskAsync(Guid id) => WithUnitOfWorkAsync(() => Tasks.GetAsync(id));

    private Task RunJobAsync() =>
        WithUnitOfWorkAsync(() => ServiceProvider.GetRequiredService<IAgentTaskCompletionJob>().ExecuteAsync());

    private IDisposable Subscribe<TEvent>(Action<TEvent> capture) where TEvent : class =>
        ServiceProvider.GetRequiredService<IDistributedEventBus>()
            .Subscribe<TEvent>(
                eventData =>
                {
                    capture(eventData);

                    return Task.CompletedTask;
                }
            );
}