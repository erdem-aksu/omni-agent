using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Docker.DotNet;
using Docker.DotNet.Models;
using Microsoft.Extensions.Configuration;
using OmniAgent.Data;
using OmniAgent.Extensions;
using OmniAgent.Nodes;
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
    private readonly IDataFilter<ISoftDelete> _softDeleteFilter;
    private readonly LocalAgentLauncher _localAgentLauncher;
    private readonly IConfiguration _configuration;

    public AgentCreateJob(
        IRepository<Agent, Guid> agentRepository,
        ISettingProvider settingProvider,
        IStringEncryptionService stringEncryptionService,
        IUnitOfWorkManager unitOfWorkManager,
        IDataFilter dataFilter,
        IDataFilter<ISoftDelete> softDeleteFilter,
        LocalAgentLauncher localAgentLauncher,
        IConfiguration configuration)
    {
        _agentRepository = agentRepository;
        _settingProvider = settingProvider;
        _stringEncryptionService = stringEncryptionService;
        _unitOfWorkManager = unitOfWorkManager;
        _dataFilter = dataFilter;
        _softDeleteFilter = softDeleteFilter;
        _localAgentLauncher = localAgentLauncher;
        _configuration = configuration;
    }

    [UnitOfWork]
    public async Task ExecuteAsync(AgentCreateJobArgs args)
    {
        using var disableConcurrency = _dataFilter.Disable<IHasConcurrencyStamp>();

        var agent = await _agentRepository.FindForJobAsync(
            _softDeleteFilter,
            args.Id,
            AgentStatus.Creating,
            AgentStatus.Error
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
                OmniAgentSettings.Agent.WorkerPeriod,
                OmniAgentSettings.Agent.MaxConcurrentAutomations
            ]
        )).ToDictionary(s => s.Name, s => s.Value);

        using var dockerClient = NodeDockerClientFactory.CreateClient(agent.Node, _stringEncryptionService);

        CreateContainerResponse container;
        try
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
            catch (DockerApiException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
            {
                // ignore
            }

            var image = NodeContainerConfig.GetImage(agent.Node);
            var imageExists = true;

            try
            {
                await dockerClient.Images.InspectImageAsync($"{image}:{agent.Version}");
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
                        FromImage = image,
                        Tag = agent.Version
                    },
                    new AuthConfig
                    {
                        Username = agent.Node.RegistryUsername ?? string.Empty,
                        Password = _stringEncryptionService.Decrypt(agent.Node.RegistryPassword) ?? string.Empty,
                        ServerAddress = agent.Node.RegistryServerAddress ?? string.Empty
                    },
                    new Progress<JSONMessage>()
                );
            }

            var apiEndpoint = agent.Node.ApiEndpoint
                              ?? throw new InvalidOperationException($"Node '{agent.Node.Name}' has no API address.");

            var containerEnv = new List<string>
            {
                "DOTNET_APP=OmniAgent.Agent",
                $"Agent__Id={agent.Id}",
                $"Agent__Name={agent.Name}",
                $"Agent__Version={agent.Version}",
                $"Agent__ClientToken={await IssueClientTokenAsync(agent.Id)}",
                $"Agent__WorkerPeriod={agentSettings[OmniAgentSettings.Agent.WorkerPeriod]}",
                $"Agent__MaxConcurrentAutomations={agentSettings[OmniAgentSettings.Agent.MaxConcurrentAutomations]}",
                $"Agent__CpuQuota={agent.ResourceLimits.CpuQuota ?? 10000}",
                $"Agent__MemoryLimit={(agent.ResourceLimits.MemoryLimit ?? 256L) * 1024 * 1024}",
                $"RemoteServices__Default__BaseUrl={apiEndpoint}",
                $"IdentityClients__Default__Authority={apiEndpoint}"
            };

            var clientSecret = _configuration[
                $"OpenIddict:Applications:{AgentClientConsts.ClientId}:ClientSecret"];

            if (!string.IsNullOrEmpty(clientSecret))
            {
                containerEnv.Add($"IdentityClients__Default__ClientSecret={clientSecret}");
                containerEnv.Add($"IdentityClients__Web__ClientSecret={clientSecret}");
            }

            var nodeToken = _stringEncryptionService.Decrypt(agent.Node.Token);

            if (!string.IsNullOrEmpty(nodeToken))
            {
                containerEnv.Add($"Agent__NodeToken={NodeTokens.DeriveAgentToken(nodeToken, agent.Id)}");
            }

            if (!string.IsNullOrWhiteSpace(agent.Node.WebEndpoint))
            {
                containerEnv.Add($"App__WebUrl={agent.Node.WebEndpoint}");
                containerEnv.Add($"IdentityClients__Web__Authority={agent.Node.WebEndpoint}");
            }

            var dockerNetwork = agent.Node.DockerNetwork;

            container = await dockerClient.Containers.CreateContainerAsync(
                new CreateContainerParameters
                {
                    Image = $"{image}:{agent.Version}",
                    Env = containerEnv,
                    Labels = new Dictionary<string, string>
                    {
                        { NodeContainerConfig.LabelName, NodeContainerConfig.GetFingerprint(agent.Node) }
                    },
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
                        BlkioWeight = agent.ResourceLimits.BlkioWeight.GetValueOrDefault(),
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

            if (agent.Status == AgentStatus.Error)
            {
                await dockerClient.StopAgentContainerAsync(agent.Id);
            }
        }
        else
        {
            agent.Status = AgentStatus.Stopped;
        }

        await _unitOfWorkManager.Current!.SaveChangesAsync();
    }

    private async Task<string> IssueClientTokenAsync(Guid agentId)
    {
        using var unitOfWork = _unitOfWorkManager.Begin(requiresNew: true);

        var token = AgentClientTokens.Issue(await _agentRepository.GetAsync(agentId));

        await unitOfWork.CompleteAsync();

        return token;
    }
}