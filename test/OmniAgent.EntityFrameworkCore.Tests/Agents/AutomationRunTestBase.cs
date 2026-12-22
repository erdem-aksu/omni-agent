using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.Agents.Jobs;
using OmniAgent.Clock;
using OmniAgent.EntityFrameworkCore;
using OmniAgent.Nodes;
using OmniAgent.Settings;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Volo.Abp.SettingManagement;

namespace OmniAgent.Agents;

public abstract class AutomationRunTestBase : OmniAgentEntityFrameworkCoreSharedTestBase
{
    protected static readonly Guid CurrentUserId = Guid.Parse("2e701e62-0953-4dd3-910b-dc6cc93ccb0d");

    protected FakeAutomationStepDispatcher Dispatcher { get; } = new();

    protected IRepository<AutomationRun, Guid> Runs => ServiceProvider.GetRequiredService<IRepository<AutomationRun, Guid>>();

    protected IRepository<AutomationStepRun, Guid> Steps => ServiceProvider.GetRequiredService<IRepository<AutomationStepRun, Guid>>();

    protected IRepository<Automation, Guid> Automations => ServiceProvider.GetRequiredService<IRepository<Automation, Guid>>();

    protected IRepository<Agent, Guid> Agents => ServiceProvider.GetRequiredService<IRepository<Agent, Guid>>();

    protected AutomationDispatchLoop CreateLoop() =>
        ActivatorUtilities.CreateInstance<AutomationDispatchLoop>(ServiceProvider, Dispatcher);

    protected AutomationRunCanceller CreateCanceller() =>
        ActivatorUtilities.CreateInstance<AutomationRunCanceller>(ServiceProvider, Dispatcher);

    protected Task<int> DispatchOnceAsync() => WithUnitOfWorkAsync(() => CreateLoop().DispatchOnceAsync());

    protected Task CancelRunAsync(Guid automationRunId) => WithUnitOfWorkAsync(() => CreateCanceller().CancelRunAsync(automationRunId));

    protected Task RunSchedulerAsync() =>
        WithUnitOfWorkAsync(() => ServiceProvider.GetRequiredService<IAutomationSchedulerJob>().ExecuteAsync());

    protected Task<AutomationRun> GetRunAsync(Guid id) =>
        WithUnitOfWorkAsync(async () =>
            await Runs.AsyncExecuter.FirstAsync((await Runs.WithDetailsAsync(x => x.Steps)).Where(x => x.Id == id)));

    protected Task<AutomationRun> GetRunForAutomationAsync(Guid automationId) =>
        WithUnitOfWorkAsync(async () =>
            await Runs.AsyncExecuter.FirstAsync((await Runs.WithDetailsAsync(x => x.Steps)).Where(x => x.AutomationId == automationId)));

    protected Task<List<AutomationRun>> GetRunsForAutomationAsync(Guid automationId) =>
        WithUnitOfWorkAsync(async () =>
            await Runs.AsyncExecuter.ToListAsync((await Runs.WithDetailsAsync(x => x.Steps)).Where(x => x.AutomationId == automationId)));

    protected Task<int> CountPendingStepsAsync() =>
        WithUnitOfWorkAsync(() => Steps.CountAsync(x => x.Status == AutomationStepStatus.Pending));

    protected Task SetStepAsync(Guid stepId, Action<AutomationStepRun> change) =>
        WithUnitOfWorkAsync(async () =>
        {
            var step = await Steps.GetAsync(stepId);
            change(step);
            await Steps.UpdateAsync(step, autoSave: true);
        });

    protected Task SetRunAsync(Guid runId, Action<AutomationRun> change) =>
        WithUnitOfWorkAsync(async () =>
        {
            var run = await Runs.GetAsync(runId);
            change(run);
            await Runs.UpdateAsync(run, autoSave: true);
        });

    protected Task SetCapacityAsync(int capacity) =>
        WithUnitOfWorkAsync(
            () => ServiceProvider.GetRequiredService<ISettingManager>()
                .SetGlobalAsync(OmniAgentSettings.Agent.MaxConcurrentAutomations, capacity.ToString())
        );

    protected Task SetStepDispatchedAsync(Guid stepId) =>
        SetStepAsync(
            stepId,
            x =>
            {
                x.Status = AutomationStepStatus.Dispatched;
                x.StartTime = DateTime.UtcNow;
                x.NextAttemptTime = DateTime.UtcNow.AddMinutes(5);
            }
        );

    protected async Task<Agent> CreateAgentAsync(Guid userId) =>
        await WithUnitOfWorkAsync(async () =>
        {
            var userRepository = ServiceProvider.GetRequiredService<IRepository<IdentityUser, Guid>>();

            if (!await userRepository.AnyAsync(x => x.Id == userId))
            {
                await userRepository.InsertAsync(new IdentityUser(userId, $"user-{userId:N}", $"{userId:N}@test.local"), autoSave: true);
            }

            var node = new Node
            {
                Name = $"node-{Guid.NewGuid():N}",
                Host = "localhost",
                Config = "{}",
                MaxAgents = 10
            };

            await ServiceProvider.GetRequiredService<IRepository<Node, Guid>>().InsertAsync(node, autoSave: true);

            var agent = new Agent(Guid.NewGuid())
            {
                Name = $"agent-{Guid.NewGuid():N}",
                Version = "latest",
                Status = AgentStatus.Stopped,
                UserId = userId,
                NodeId = node.Id
            };

            await Agents.InsertAsync(agent, autoSave: true);

            return agent;
        });

    protected async Task<List<Agent>> CreateAgentsAsync(int count) =>
        await WithUnitOfWorkAsync(async () =>
        {
            var userRepository = ServiceProvider.GetRequiredService<IRepository<IdentityUser, Guid>>();

            if (!await userRepository.AnyAsync(x => x.Id == CurrentUserId))
            {
                await userRepository.InsertAsync(
                    new IdentityUser(CurrentUserId, $"user-{CurrentUserId:N}", $"{CurrentUserId:N}@test.local"),
                    autoSave: true
                );
            }

            var node = new Node
            {
                Name = $"node-{Guid.NewGuid():N}",
                Host = "localhost",
                Config = "{}",
                MaxAgents = 100
            };

            await ServiceProvider.GetRequiredService<IRepository<Node, Guid>>().InsertAsync(node, autoSave: true);

            var agents = Enumerable.Range(0, count)
                .Select(
                    index => new Agent(Guid.NewGuid())
                    {
                        Name = $"agent-{index}-{Guid.NewGuid():N}",
                        Version = "latest",
                        Status = AgentStatus.Stopped,
                        UserId = CurrentUserId,
                        NodeId = node.Id
                    }
                )
                .ToList();

            await Agents.InsertManyAsync(agents, autoSave: true);

            return agents;
        });

    protected async Task<Automation> CreateAutomationAsync(
        Guid agentId,
        DateTime? nextExecution = null,
        DateTimeExpression? interval = null,
        params AutomationStep[] steps) =>
        await WithUnitOfWorkAsync(async () =>
            {
                var automation = new Automation
                {
                    UserId = CurrentUserId,
                    Name = $"automation-{Guid.NewGuid():N}",
                    Description = "Runs the automation.",
                    Type = nextExecution == null ? AutomationType.Manual : AutomationType.Scheduled,
                    IsActive = true,
                    NextExecution = nextExecution,
                    Interval = interval,
                    Steps = steps.Select(x => EnsureTarget(x, agentId)).ToList(),
                    Timeout = TimeSpan.FromHours(1)
                };

                await Automations.InsertAsync(automation, autoSave: true);

                return automation;
            }
        );

    protected Task<AutomationRun?> StartRunAsync(Automation automation, AutomationType triggerType = AutomationType.Manual) =>
        WithUnitOfWorkAsync(
            () => ServiceProvider.GetRequiredService<IAutomationRunStarter>()
                .StartAsync(new AutomationRunStartInput { Automation = automation, TriggerType = triggerType })
        );

    private static AutomationStep EnsureTarget(AutomationStep step, Guid agentId)
    {
        step.TargetAgentId ??= agentId;

        return step;
    }

    protected async Task<AutomationRun> QueueRunAsync(params AutomationStep[] steps)
    {
        var agents = await CreateAgentsAsync(1);
        var automation = await CreateAutomationAsync(
            agents[0].Id,
            DateTime.UtcNow.AddMinutes(-1),
            new DateTimeExpression(TimeSpan.FromMinutes(5)),
            steps
        );

        await RunSchedulerAsync();

        return await GetRunForAutomationAsync(automation.Id);
    }

    protected static AutomationStep Step(
        int order,
        AutomationStepErrorPolicy policy = AutomationStepErrorPolicy.Stop,
        int? compensateOrder = null) =>
        new()
        {
            Order = order,
            Name = $"Step {order}",
            Action = "Local-Echo",
            ExecutionType = AutomationStepExecutionType.Direct,
            ErrorPolicy = policy,
            CompensateStepOrder = compensateOrder
        };

    protected static AutomationStepDispatchResult Completed(string result = "done", bool? loopCompleted = null) =>
        AutomationStepDispatchResult.FromStepResult(
            new AgentStepDispatchResultDto
            {
                Success = true,
                Status = AgentRunStatus.Completed,
                Result = result,
                LoopCompleted = loopCompleted
            }
        );

    protected static AutomationStepDispatchResult Failed(string error = "boom") =>
        AutomationStepDispatchResult.FromStepResult(
            new AgentStepDispatchResultDto
            {
                Success = false,
                Status = AgentRunStatus.Failed,
                ErrorMessage = error
            }
        );

    protected sealed class FakeAutomationStepDispatcher : IAutomationStepDispatcher
    {
        private readonly object _lock = new();
        private int _concurrent;

        public List<AgentStepDispatchDto> Dispatched { get; } = [];

        public List<(Guid AgentId, Guid AgentRunId)> Cancelled { get; } = [];

        public Func<AgentStepDispatchDto, Task<AutomationStepDispatchResult>> Handler { get; set; } = _ => Task.FromResult(Completed());

        public int MaxConcurrent { get; private set; }

        public async Task<AutomationStepDispatchResult> DispatchAsync(
            Guid ownerUserId,
            AgentStepDispatchDto input,
            CancellationToken cancellationToken = default)
        {
            lock (_lock)
            {
                Dispatched.Add(input);
                _concurrent++;
                MaxConcurrent = Math.Max(MaxConcurrent, _concurrent);
            }

            try
            {
                await Task.Yield();

                return await Handler(input);
            }
            finally
            {
                lock (_lock)
                {
                    _concurrent--;
                }
            }
        }

        public Task CancelAsync(
            Guid targetAgentId,
            IReadOnlyCollection<Guid> agentRunIds,
            CancellationToken cancellationToken = default)
        {
            lock (_lock)
            {
                Cancelled.AddRange(agentRunIds.Select(x => (targetAgentId, x)));
            }

            return Task.CompletedTask;
        }
    }
}