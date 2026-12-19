using System;
using System.Net;
using System.Threading.Tasks;
using Docker.DotNet;
using Docker.DotNet.Models;
using OmniAgent.BackgroundJobs;
using OmniAgent.Nodes;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Security.Encryption;
using Volo.Abp.Uow;

namespace OmniAgent.Agents.Jobs;

public class AgentUpdateJob : IAgentUpdateJob, ITransientDependency
{
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly IStringEncryptionService _stringEncryptionService;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly IDataFilter _dataFilter;
    private readonly IDataFilter<ISoftDelete> _softDeleteFilter;
    private readonly IHangfireJobManager _hangfireJobManager;
    private readonly LocalAgentLauncher _localAgentLauncher;

    public AgentUpdateJob(
        IRepository<Agent, Guid> agentRepository,
        IStringEncryptionService stringEncryptionService,
        IUnitOfWorkManager unitOfWorkManager,
        IDataFilter dataFilter,
        IDataFilter<ISoftDelete> softDeleteFilter,
        IHangfireJobManager hangfireJobManager,
        LocalAgentLauncher localAgentLauncher)
    {
        _agentRepository = agentRepository;
        _stringEncryptionService = stringEncryptionService;
        _unitOfWorkManager = unitOfWorkManager;
        _dataFilter = dataFilter;
        _softDeleteFilter = softDeleteFilter;
        _hangfireJobManager = hangfireJobManager;
        _localAgentLauncher = localAgentLauncher;
    }

    [UnitOfWork]
    public async Task ExecuteAsync(AgentUpdateJobArgs args)
    {
        using var disableConcurrency = _dataFilter.Disable<IHasConcurrencyStamp>();

        var agent = await _agentRepository.FindForJobAsync(
            _softDeleteFilter,
            args.Id,
            AgentStatus.Running,
            AgentStatus.Stopped,
            AgentStatus.Restarting,
            AgentStatus.Error
        );

        if (agent == null)
        {
            return;
        }

        if (agent.Node.IsDisabled && args.NewStatus is AgentStatus.Running or AgentStatus.Restarting)
        {
            agent.Status = AgentStatus.Error;
            await _unitOfWorkManager.Current!.SaveChangesAsync();
            return;
        }

        if (agent.Node.Kind == NodeKind.Docker
            && agent.ContainerId == null
            && args.NewStatus is AgentStatus.Running or AgentStatus.Restarting)
        {
            agent.Status = AgentStatus.Creating;
            await _unitOfWorkManager.Current!.SaveChangesAsync();
            await _hangfireJobManager.EnqueueAsync<IAgentCreateJob>(new AgentCreateJobArgs(agent.Id));
            return;
        }

        if (agent.ContainerId == null || agent.Node.Kind != NodeKind.Docker)
        {
            switch (args.NewStatus)
            {
                case AgentStatus.Running:
                    agent.Status = !_localAgentLauncher.Manages(agent.Node) || _localAgentLauncher.TryStart(agent)
                        ? AgentStatus.Running
                        : AgentStatus.Error;
                    break;
                case AgentStatus.Stopped:
                    _localAgentLauncher.TryStop(agent.Id);
                    agent.Status = AgentStatus.Stopped;
                    break;
                case AgentStatus.Restarting:
                    agent.Status = !_localAgentLauncher.Manages(agent.Node) || _localAgentLauncher.TryRestart(agent)
                        ? AgentStatus.Running
                        : AgentStatus.Error;
                    break;
                default:
                    agent.Status = args.NewStatus;
                    break;
            }

            await _unitOfWorkManager.Current!.SaveChangesAsync();
            return;
        }

        using var dockerClient = NodeDockerClientFactory.CreateClient(agent.Node, _stringEncryptionService);

        ContainerInspectResponse container;
        try
        {
            container = await dockerClient.Containers.InspectContainerAsync($"omni-agent-{agent.Id}");
        }
        catch (DockerApiException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            agent.Status = AgentStatus.Error;
            await _unitOfWorkManager.Current!.SaveChangesAsync();
            return;
        }

        switch (args.NewStatus)
        {
            case AgentStatus.Running:
                if (!container.State.Running)
                {
                    await dockerClient.Containers.StartContainerAsync($"omni-agent-{agent.Id}", new ContainerStartParameters());
                }

                agent.Status = AgentStatus.Running;
                break;
            case AgentStatus.Stopped:
                if (container.State.Running)
                {
                    await dockerClient.Containers.StopContainerAsync($"omni-agent-{agent.Id}", new ContainerStopParameters());
                }

                agent.Status = AgentStatus.Stopped;
                break;
            case AgentStatus.Restarting:
                await dockerClient.Containers.RestartContainerAsync($"omni-agent-{agent.Id}", new ContainerRestartParameters());
                agent.Status = AgentStatus.Running;
                break;
        }

        await _unitOfWorkManager.Current!.SaveChangesAsync();
    }
}