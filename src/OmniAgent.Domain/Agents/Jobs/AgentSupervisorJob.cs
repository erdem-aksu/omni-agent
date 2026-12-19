using System;
using System.Collections.Concurrent;
using System.Linq;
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

    private static readonly ConcurrentDictionary<Guid, int> _failedAttempts = new();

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

        var agents = await _agentRepository.GetListAsync(
            x => (x.Status == AgentStatus.Running || x.Status == AgentStatus.Stopped) &&
                 (x.Node.Kind == NodeKind.Docker || (x.ContainerId == null && x.Node.Kind == NodeKind.LocalWorker))
        );

        var nodes = await _nodeRepository.GetListAsync();
        var nodeById = nodes.ToDictionary(x => x.Id);

        var dirty = false;

        if (DateTime.UtcNow - _startedAtUtc > TimeSpan.FromSeconds(NodeConsts.OfflineThresholdSeconds))
        {
            dirty = await _offlineMonitor.MarkOfflineAsync(nodes, agents);
        }

        var moved = await _agentReassigner.ReassignAsync(nodes);

        foreach (var agent in agents.Where(x => !moved.Contains(x.Id)))
        {
            if (!nodeById.TryGetValue(agent.NodeId, out var node))
            {
                continue;
            }

            if (node.IsDisabled && agent.Status == AgentStatus.Running)
            {
                continue;
            }

            if (node.Kind == NodeKind.LocalWorker)
            {
                if (_localAgentLauncher.Manages(node))
                {
                    dirty |= ReconcileLocalAgent(agent);
                }
            }
            else
            {
                dirty |= await ReconcileDockerAgentAsync(agent, node);
            }
        }

        var failedAgents = await _agentRepository.GetListAsync(
            x => x.Status == AgentStatus.Error && x.Node.Kind == NodeKind.Docker && !x.Node.IsDisabled
        );

        foreach (var agent in failedAgents.Where(x => !moved.Contains(x.Id)))
        {
            if (nodeById.TryGetValue(agent.NodeId, out var node))
            {
                await RecreateStaleContainerAsync(agent, node);
            }
        }

        var restartingBefore = DateTime.UtcNow.AddSeconds(-StuckRestartSeconds);
        var creatingBefore = DateTime.UtcNow.AddSeconds(-StuckCreateSeconds);
        var stuckAgents = await _agentRepository.GetListAsync(
            x => (x.Status == AgentStatus.Restarting
                  && (x.LastModificationTime ?? x.CreationTime) < restartingBefore)
                 || (x.Status == AgentStatus.Creating
                     && x.Node.Kind == NodeKind.Docker
                     && (x.LastModificationTime ?? x.CreationTime) < creatingBefore)
        );

        foreach (var agent in stuckAgents.Where(x => !moved.Contains(x.Id)))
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
            dirty = true;
        }

        if (dirty)
        {
            await _unitOfWorkManager.Current!.SaveChangesAsync();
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

    private bool ReconcileLocalAgent(Agent agent)
    {
        if (agent.Status == AgentStatus.Running)
        {
            if (_localAgentLauncher.HasTrackedWorker(agent.Id))
            {
                _failedAttempts.TryRemove(agent.Id, out _);
                return false;
            }

            if (RegisterFailedAttempt(agent.Id))
            {
                agent.Status = AgentStatus.Error;
                return true;
            }

            return _localAgentLauncher.TryStart(agent);
        }

        if (_localAgentLauncher.HasTrackedWorker(agent.Id))
        {
            _localAgentLauncher.TryStop(agent.Id);
        }

        _failedAttempts.TryRemove(agent.Id, out _);
        return false;
    }

    private async Task<bool> ReconcileDockerAgentAsync(Agent agent, Node node)
    {
        var dirty = false;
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
                    dirty = true;
                }

                _failedAttempts.TryRemove(agent.Id, out _);
                return dirty;
            }

            if (container == null)
            {
                if (RegisterFailedAttempt(agent.Id))
                {
                    agent.Status = AgentStatus.Error;
                    return true;
                }

                agent.ContainerId = null;
                await EnqueueCreateAsync(agent);
                return false;
            }

            if (!NodeContainerConfig.IsCurrent(node, container.Config?.Labels))
            {
                if (RegisterFailedAttempt(agent.Id))
                {
                    agent.Status = AgentStatus.Error;
                    await dockerClient.StopAgentContainerAsync(agent.Id);
                    return true;
                }

                agent.ContainerId = container.ID;
                await EnqueueCreateAsync(agent);
                return false;
            }

            if (container.State?.Running != true)
            {
                if (RegisterFailedAttempt(agent.Id))
                {
                    agent.Status = AgentStatus.Error;
                    await dockerClient.StopAgentContainerAsync(agent.Id);
                    return true;
                }

                await dockerClient.Containers.StartContainerAsync(containerName, new ContainerStartParameters());
                return false;
            }

            if (IsHeartbeatStale(node))
            {
                if (RegisterFailedAttempt(agent.Id))
                {
                    agent.Status = AgentStatus.Error;
                    await dockerClient.StopAgentContainerAsync(agent.Id);
                    return true;
                }

                await dockerClient.Containers.RestartContainerAsync(containerName, new ContainerRestartParameters());
                return false;
            }

            _failedAttempts.TryRemove(agent.Id, out _);
            return dirty;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Docker supervisor failed for agent {AgentId}", agent.Id);

            // An unreachable daemon is the node's failure, not the agent's; the node is reported offline instead.
            if (ex is not DockerApiException && node.LastHeartbeatAtUtc.HasValue)
            {
                return dirty;
            }

            if (RegisterFailedAttempt(agent.Id))
            {
                agent.Status = AgentStatus.Error;
                return true;
            }

            return dirty;
        }
    }

    private async Task EnqueueCreateAsync(Agent agent)
    {
        agent.Status = AgentStatus.Creating;
        await _unitOfWorkManager.Current!.SaveChangesAsync();
        await _hangfireJobManager.EnqueueAsync<IAgentCreateJob>(new AgentCreateJobArgs(agent.Id));
    }

    private static bool RegisterFailedAttempt(Guid agentId)
    {
        var attempts = _failedAttempts.AddOrUpdate(agentId, 1, (_, count) => count + 1);

        if (attempts > MaxRestartAttempts)
        {
            _failedAttempts.TryRemove(agentId, out _);
            return true;
        }

        return false;
    }

    private static bool IsHeartbeatStale(Node node) =>
        node.LastHeartbeatAtUtc.HasValue &&
        DateTime.UtcNow - node.LastHeartbeatAtUtc.Value > TimeSpan.FromSeconds(HangHeartbeatThresholdSeconds);

}