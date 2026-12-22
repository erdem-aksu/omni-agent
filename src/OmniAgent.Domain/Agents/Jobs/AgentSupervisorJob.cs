using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Net;
using System.Threading.Tasks;
using Docker.DotNet;
using Docker.DotNet.Models;
using Microsoft.Extensions.Logging;
using OmniAgent.BackgroundJobs;
using OmniAgent.Nodes;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Security.Encryption;
using Volo.Abp.Uow;

namespace OmniAgent.Agents.Jobs;

public class AgentSupervisorJob : IAgentSupervisorJob, ITransientDependency
{
    private const int MaxRestartAttempts = 3;
    private const int HangHeartbeatThresholdSeconds = 180;
    private const int StuckRestartSeconds = 120;
    private const int StuckCreateSeconds = 600;

    private static readonly Expression<Func<Agent, bool>> IsReconcilable = x =>
        (x.Status == AgentStatus.Running || x.Status == AgentStatus.Stopped)
        && (x.Node.Kind == NodeKind.Docker || (x.ContainerId == null && x.Node.Kind == NodeKind.LocalWorker));

    private static readonly Expression<Func<Agent, bool>> IsFailedOnDockerNode = x =>
        x.Status == AgentStatus.Error && x.Node.Kind == NodeKind.Docker && !x.Node.IsDisabled;

    // Heartbeats could not arrive while this process was down, so none count as missed right after a start.
    private static readonly DateTime _startedAtUtc = DateTime.UtcNow;

    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly IRepository<Node, Guid> _nodeRepository;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly IDataFilter _dataFilter;
    private readonly IStringEncryptionService _stringEncryptionService;
    private readonly IHangfireJobManager _hangfireJobManager;
    private readonly LocalAgentLauncher _localAgentLauncher;
    private readonly NodeOfflineMonitor _offlineMonitor;
    private readonly NodeAgentReassigner _agentReassigner;
    private readonly ILogger<AgentSupervisorJob> _logger;

    public AgentSupervisorJob(
        IRepository<Agent, Guid> agentRepository,
        IRepository<Node, Guid> nodeRepository,
        IUnitOfWorkManager unitOfWorkManager,
        IDataFilter dataFilter,
        IStringEncryptionService stringEncryptionService,
        IHangfireJobManager hangfireJobManager,
        LocalAgentLauncher localAgentLauncher,
        NodeOfflineMonitor offlineMonitor,
        NodeAgentReassigner agentReassigner,
        ILogger<AgentSupervisorJob> logger)
    {
        _agentRepository = agentRepository;
        _nodeRepository = nodeRepository;
        _unitOfWorkManager = unitOfWorkManager;
        _dataFilter = dataFilter;
        _stringEncryptionService = stringEncryptionService;
        _hangfireJobManager = hangfireJobManager;
        _localAgentLauncher = localAgentLauncher;
        _offlineMonitor = offlineMonitor;
        _agentReassigner = agentReassigner;
        _logger = logger;
    }

    [UnitOfWork]
    public async Task ExecuteAsync()
    {
        using var disableConcurrency = _dataFilter.Disable<IHasConcurrencyStamp>();

        var agents = await _agentRepository.GetListAsync(IsReconcilable);
        var nodes = await _nodeRepository.GetListAsync();
        var nodeById = nodes.ToDictionary(x => x.Id);

        if (DateTime.UtcNow - _startedAtUtc > TimeSpan.FromSeconds(NodeConsts.OfflineThresholdSeconds)
            && await _offlineMonitor.MarkOfflineAsync(nodes, agents))
        {
            await _unitOfWorkManager.Current!.SaveChangesAsync();
        }

        var moved = await _agentReassigner.ReassignAsync(nodes);

        await ForEachFreshAsync(
            agents.Select(x => x.Id).Where(x => !moved.Contains(x)),
            IsReconcilable,
            agent => ReconcileAsync(agent, nodeById)
        );

        var failedAgents = await _agentRepository.GetListAsync(IsFailedOnDockerNode);

        await ForEachFreshAsync(
            failedAgents.Select(x => x.Id).Where(x => !moved.Contains(x)),
            IsFailedOnDockerNode,
            async agent =>
            {
                if (nodeById.TryGetValue(agent.NodeId, out var node))
                {
                    await RecreateStaleContainerAsync(agent, node);
                }
            }
        );

        var restartingBefore = DateTime.UtcNow.AddSeconds(-StuckRestartSeconds);
        var creatingBefore = DateTime.UtcNow.AddSeconds(-StuckCreateSeconds);
        Expression<Func<Agent, bool>> isStuck = x =>
            (x.Status == AgentStatus.Restarting
             && (x.LastModificationTime ?? x.CreationTime) < restartingBefore)
            || (x.Status == AgentStatus.Creating
                && x.Node.Kind == NodeKind.Docker
                && (x.LastModificationTime ?? x.CreationTime) < creatingBefore);
        var stuckAgents = await _agentRepository.GetListAsync(isStuck);

        await ForEachFreshAsync(
            stuckAgents.Select(x => x.Id).Where(x => !moved.Contains(x)),
            isStuck,
            async agent =>
            {
                if (agent.Status == AgentStatus.Creating)
                {
                    await _hangfireJobManager.EnqueueAsync<IAgentCreateJob>(new AgentCreateJobArgs(agent.Id));
                }
                else
                {
                    await _hangfireJobManager.EnqueueAsync<IAgentUpdateJob>(
                        new AgentUpdateJobArgs(agent.Id) { NewStatus = AgentStatus.Running }
                    );
                }

                agent.LastModificationTime = DateTime.UtcNow;
            }
        );
    }

    // Each agent is re-read in its own unit of work right before its side effects, so a stop, delete or
    // move made since the lists were loaded is never overwritten by a stale snapshot.
    private async Task ForEachFreshAsync(
        IEnumerable<Guid> agentIds,
        Expression<Func<Agent, bool>> predicate,
        Func<Agent, Task> action)
    {
        foreach (var agentId in agentIds)
        {
            using var unitOfWork = _unitOfWorkManager.Begin(requiresNew: true);

            var agent = await _agentRepository.AsyncExecuter.FirstOrDefaultAsync(
                (await _agentRepository.WithDetailsAsync(x => x.Node)).Where(predicate).Where(x => x.Id == agentId)
            );

            if (agent == null)
            {
                continue;
            }

            await action(agent);
            await unitOfWork.CompleteAsync();
        }
    }

    private async Task ReconcileAsync(Agent agent, Dictionary<Guid, Node> nodeById)
    {
        if (!nodeById.TryGetValue(agent.NodeId, out var node) || (node.IsDisabled && agent.Status == AgentStatus.Running))
        {
            return;
        }

        if (node.Kind == NodeKind.LocalWorker)
        {
            if (_localAgentLauncher.Manages(node))
            {
                ReconcileLocalAgent(agent);
            }
        }
        else
        {
            await ReconcileDockerAgentAsync(agent, node);
        }
    }

    private async Task RecreateStaleContainerAsync(Agent agent, Node node)
    {
        try
        {
            using var dockerClient = NodeDockerClientFactory.CreateClient(node, _stringEncryptionService);

            var container = await dockerClient.Containers.InspectContainerAsync($"omni-agent-{agent.Id}");

            if (!NodeContainerConfig.IsCurrent(node, container.Config?.Labels))
            {
                agent.ContainerId = container.ID;
                await EnqueueCreateAsync(agent);
            }
        }
        catch (DockerApiException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            // ignore
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Docker supervisor failed for agent {AgentId}", agent.Id);
        }
    }

    private void ReconcileLocalAgent(Agent agent)
    {
        if (agent.Status == AgentStatus.Running && !_localAgentLauncher.HasTrackedWorker(agent.Id))
        {
            if (_localAgentLauncher.TryStart(agent))
            {
                agent.FailedAttempts = 0;
                return;
            }

            if (RegisterFailedAttempt(agent))
            {
                agent.Status = AgentStatus.Error;
            }

            return;
        }

        if (agent.Status != AgentStatus.Running && _localAgentLauncher.HasTrackedWorker(agent.Id))
        {
            _localAgentLauncher.TryStop(agent.Id);
        }

        agent.FailedAttempts = 0;
    }

    private async Task ReconcileDockerAgentAsync(Agent agent, Node node)
    {
        var containerName = $"omni-agent-{agent.Id}";

        try
        {
            using var dockerClient = NodeDockerClientFactory.CreateClient(node, _stringEncryptionService);

            ContainerInspectResponse? container = null;

            try
            {
                container = await dockerClient.Containers.InspectContainerAsync(containerName);
            }
            catch (DockerApiException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
            {
                // container missing
            }

            if (agent.Status == AgentStatus.Stopped)
            {
                if (container?.State?.Running == true)
                {
                    await dockerClient.Containers.StopContainerAsync(containerName, new ContainerStopParameters());
                }

                if (container == null && agent.ContainerId != null)
                {
                    agent.ContainerId = null;
                }

                agent.FailedAttempts = 0;
                return;
            }

            if (container == null)
            {
                if (RegisterFailedAttempt(agent))
                {
                    agent.Status = AgentStatus.Error;
                    return;
                }

                agent.ContainerId = null;
                await EnqueueCreateAsync(agent);
                return;
            }

            if (!NodeContainerConfig.IsCurrent(node, container.Config?.Labels))
            {
                if (RegisterFailedAttempt(agent))
                {
                    agent.Status = AgentStatus.Error;
                    await dockerClient.StopAgentContainerAsync(agent.Id);
                    return;
                }

                agent.ContainerId = container.ID;
                await EnqueueCreateAsync(agent);
                return;
            }

            if (container.State?.Running != true)
            {
                if (RegisterFailedAttempt(agent))
                {
                    agent.Status = AgentStatus.Error;
                    await dockerClient.StopAgentContainerAsync(agent.Id);
                    return;
                }

                await dockerClient.Containers.StartContainerAsync(containerName, new ContainerStartParameters());
                return;
            }

            if (IsHeartbeatStale(node))
            {
                if (RegisterFailedAttempt(agent))
                {
                    agent.Status = AgentStatus.Error;
                    await dockerClient.StopAgentContainerAsync(agent.Id);
                    return;
                }

                await dockerClient.Containers.RestartContainerAsync(containerName, new ContainerRestartParameters());
                return;
            }

            agent.FailedAttempts = 0;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Docker supervisor failed for agent {AgentId}", agent.Id);

            // An unreachable daemon is the node's failure, not the agent's; the node is reported offline instead.
            if (ex is not DockerApiException && node.LastHeartbeatAtUtc.HasValue)
            {
                return;
            }

            if (RegisterFailedAttempt(agent))
            {
                agent.Status = AgentStatus.Error;
            }
        }
    }

    private async Task EnqueueCreateAsync(Agent agent)
    {
        agent.Status = AgentStatus.Creating;
        await _hangfireJobManager.EnqueueAsync<IAgentCreateJob>(new AgentCreateJobArgs(agent.Id));
    }

    private static bool RegisterFailedAttempt(Agent agent)
    {
        if (++agent.FailedAttempts <= MaxRestartAttempts)
        {
            return false;
        }

        agent.FailedAttempts = 0;

        return true;
    }

    private static bool IsHeartbeatStale(Node node) =>
        node.LastHeartbeatAtUtc.HasValue &&
        DateTime.UtcNow - node.LastHeartbeatAtUtc.Value > TimeSpan.FromSeconds(HangHeartbeatThresholdSeconds);

}