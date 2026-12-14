using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Docker.DotNet;
using Docker.DotNet.Models;
using OmniAgent.Data;
using OmniAgent.Extensions;
using OmniAgent.Settings;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Security.Encryption;
using Volo.Abp.Settings;
using Volo.Abp.Uow;

namespace OmniAgent.Agents.Jobs;

public class AgentCreateJob : IAgentCreateJob, ITransientDependency
{
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly ISettingProvider _settingProvider;
    private readonly IStringEncryptionService _stringEncryptionService;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly IDataFilter _dataFilter;
    private readonly LocalAgentLauncher _localAgentLauncher;

    public AgentCreateJob(
        IRepository<Agent, Guid> agentRepository,
        ISettingProvider settingProvider,
        IStringEncryptionService stringEncryptionService,
        IUnitOfWorkManager unitOfWorkManager,
        IDataFilter dataFilter,
        LocalAgentLauncher localAgentLauncher)
    {
        _agentRepository = agentRepository;
        _settingProvider = settingProvider;
        _stringEncryptionService = stringEncryptionService;
        _unitOfWorkManager = unitOfWorkManager;
        _dataFilter = dataFilter;
        _localAgentLauncher = localAgentLauncher;
    }

    [UnitOfWork]
    public async Task ExecuteAsync(AgentCreateJobArgs args)
    {
        using var disableConcurrency = _dataFilter.Disable<IHasConcurrencyStamp>();

        var agent = await _agentRepository.FindAsync(
            a => a.Id == args.Id && (a.Status == AgentStatus.Creating || a.Status == AgentStatus.Error),
            q => q.Include(a => a.Node)
        );

        if (agent == null)
        {
            return;
        }

        if (agent.Node.IsDisabled)
        {
            agent.Status = AgentStatus.Error;
            await _unitOfWorkManager.Current!.SaveChangesAsync();
            return;
        }

        if (agent.Node.Kind == Nodes.NodeKind.LocalWorker)
        {
            if (args.ShouldStart)
            {
                agent.Status = !_localAgentLauncher.Manages(agent.Node) || _localAgentLauncher.TryStart(agent)
                    ? AgentStatus.Running
                    : AgentStatus.Error;
            }
            else
            {
                agent.Status = AgentStatus.Stopped;
            }

            await _unitOfWorkManager.Current!.SaveChangesAsync();
            return;
        }

        var agentSettings = (await _settingProvider.GetAllAsync(
            [
                OmniAgentSettings.Agent.ContainerImage,
                OmniAgentSettings.Agent.ContainerImageServerAddress,
                OmniAgentSettings.Agent.ContainerImageUsername,
                OmniAgentSettings.Agent.ContainerImagePassword,
                OmniAgentSettings.Agent.WorkerPeriod,
                OmniAgentSettings.Agent.MaxConcurrentAutomations,
                OmniAgentSettings.Agent.ApiEndpoint,
                OmniAgentSettings.Agent.WebEndpoint,
                OmniAgentSettings.Agent.DockerNetwork
            ]
        )).ToDictionary(s => s.Name, s => s.Value);

        using var dockerClient = NodeDockerClientFactory.CreateClient(agent.Node, _stringEncryptionService);

        if (!string.IsNullOrEmpty(agent.ContainerId) || agent.Status == AgentStatus.Error)
        {
            try
            {
                await dockerClient.Containers.RemoveContainerAsync(
                    $"omni-agent-{agent.Id}",
                    new ContainerRemoveParameters
                    {
                        Force = true
                    }
                );
            }
            catch
            {
                // ignored
            }
        }

        CreateContainerResponse container;
        try
        {
            var imageExists = true;

            try
            {
                await dockerClient.Images.InspectImageAsync(
                    agentSettings[OmniAgentSettings.Agent.ContainerImage] + ":" + agent.Version
                );
            }
            catch (DockerApiException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
            {
                imageExists = false;
            }

            if (!imageExists)
            {
                await dockerClient.Images.CreateImageAsync(
                    new ImagesCreateParameters
                    {
                        FromImage = agentSettings[OmniAgentSettings.Agent.ContainerImage],
                        Tag = agent.Version
                    },
                    new AuthConfig
                    {
                        Username = agentSettings[OmniAgentSettings.Agent.ContainerImageUsername],
                        Password = agentSettings[OmniAgentSettings.Agent.ContainerImagePassword],
                        ServerAddress = agentSettings[OmniAgentSettings.Agent.ContainerImageServerAddress]
                    },
                    new Progress<JSONMessage>()
                );
            }

            var containerEnv = new List<string>
            {
                "DOTNET_APP=OmniAgent.Agent",
                $"Agent__Id={agent.Id}",
                $"Agent__Name={agent.Name}",
                $"Agent__Version={agent.Version}",
                $"Agent__ClientToken={AgentClientTokens.Issue(agent)}",
                $"Agent__WorkerPeriod={agentSettings[OmniAgentSettings.Agent.WorkerPeriod]}",
                $"Agent__MaxConcurrentAutomations={agentSettings[OmniAgentSettings.Agent.MaxConcurrentAutomations]}",
                $"Agent__CpuQuota={agent.ResourceLimits.CpuQuota ?? 10000}",
                $"Agent__MemoryLimit={(agent.ResourceLimits.MemoryLimit ?? 256L) * 1024 * 1024}",
                $"RemoteServices__Default__BaseUrl={agentSettings[OmniAgentSettings.Agent.ApiEndpoint]}",
                $"IdentityClients__Default__Authority={agentSettings[OmniAgentSettings.Agent.ApiEndpoint]}"
            };

            if (!string.IsNullOrEmpty(agent.Node.Token))
            {
                containerEnv.Add($"Agent__NodeToken={_stringEncryptionService.Decrypt(agent.Node.Token)}");
            }

            var webEndpoint = agentSettings[OmniAgentSettings.Agent.WebEndpoint];

            if (!string.IsNullOrWhiteSpace(webEndpoint))
            {
                containerEnv.Add($"App__WebUrl={webEndpoint}");
            }

            var dockerNetwork = agentSettings[OmniAgentSettings.Agent.DockerNetwork];

            container = await dockerClient.Containers.CreateContainerAsync(
                new CreateContainerParameters
                {
                    Image = agentSettings[OmniAgentSettings.Agent.ContainerImage] + ":" + agent.Version,
                    Env = containerEnv,
                    Name = $"omni-agent-{agent.Id}",
                    HostConfig = new HostConfig
                    {
                        RestartPolicy = new RestartPolicy
                        {
                            Name = RestartPolicyKind.UnlessStopped
                        },
                        Memory = (agent.ResourceLimits.MemoryLimit ?? 256L) * 1024 * 1024,
                        MemorySwap = (agent.ResourceLimits.MemoryLimit ?? 256L) * 1024 * 1024 * 2,
                        CPUQuota = agent.ResourceLimits.CpuQuota ?? 10000,
                        CPUShares = agent.ResourceLimits.CpuShares ?? 64,
                        BlkioWeight = agent.ResourceLimits.BlkioWeight ?? 500,
                        SecurityOpt = ["no-new-privileges"],
                        CapDrop = ["ALL"],
                        PidsLimit = 512
                    },
                    NetworkingConfig = string.IsNullOrWhiteSpace(dockerNetwork)
                        ? null
                        : new NetworkingConfig
                        {
                            EndpointsConfig = new Dictionary<string, EndpointSettings>
                            {
                                {
                                    dockerNetwork,
                                    new EndpointSettings
                                    {
                                        NetworkID = dockerNetwork
                                    }
                                }
                            }
                        }
                }
            );
        }
        catch
        {
            agent.Status = AgentStatus.Error;
            await _unitOfWorkManager.Current!.SaveChangesAsync();
            throw;
        }

        agent.ContainerId = container.ID;

        if (args.ShouldStart)
        {
            await dockerClient.Containers.StartContainerAsync($"omni-agent-{agent.Id}", new ContainerStartParameters());

            var startTime = DateTime.UtcNow;
            var timeout = TimeSpan.FromSeconds(30);

            ContainerInspectResponse? containerInspect = null;
            while (agent.Status == AgentStatus.Creating && DateTime.UtcNow - startTime < timeout)
            {
                containerInspect = await dockerClient.Containers.InspectContainerAsync($"omni-agent-{agent.Id}");

                if (containerInspect.State.ExitCode != 0)
                {
                    agent.Status = AgentStatus.Error;
                    break;
                }

                await Task.Delay(RandomHelper.GetRandom(1000, 5000));
            }

            agent.Status = containerInspect?.State.Status switch
            {
                "created" => AgentStatus.Running,
                "running" => AgentStatus.Running,
                _ => AgentStatus.Error
            };
        }
        else
        {
            agent.Status = AgentStatus.Stopped;
        }

        await _unitOfWorkManager.Current!.SaveChangesAsync();
    }
}