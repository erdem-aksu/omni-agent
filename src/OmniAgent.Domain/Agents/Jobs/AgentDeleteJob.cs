using System;
using System.Security.Cryptography.X509Certificates;
using System.Threading.Tasks;
using Docker.DotNet;
using Docker.DotNet.Models;
using Docker.DotNet.X509;
using OmniAgent.Data;
using OmniAgent.Extensions;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Security.Encryption;
using Volo.Abp.Uow;

namespace OmniAgent.Agents.Jobs;

public class AgentDeleteJob : IAgentDeleteJob, ITransientDependency
{
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly IStringEncryptionService _stringEncryptionService;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly IDataFilter<ISoftDelete> _softDeleteFilter;
    private readonly IDataFilter _dataFilter;

    public AgentDeleteJob(
        IRepository<Agent, Guid> agentRepository,
        IStringEncryptionService stringEncryptionService,
        IUnitOfWorkManager unitOfWorkManager,
        IDataFilter<ISoftDelete> softDeleteFilter,
        IDataFilter dataFilter)
    {
        _agentRepository = agentRepository;
        _stringEncryptionService = stringEncryptionService;
        _unitOfWorkManager = unitOfWorkManager;
        _softDeleteFilter = softDeleteFilter;
        _dataFilter = dataFilter;
    }

    [UnitOfWork]
    public async Task ExecuteAsync(AgentDeleteJobArgs args)
    {
        using var disableConcurrency = _dataFilter.Disable<IHasConcurrencyStamp>();

        Agent? agent;
        using (_softDeleteFilter.Disable())
        {
            agent = await _agentRepository.FindAsync(
                a => a.Id == args.Id && a.ContainerId != null,
                q => q.Include(a => a.Node)
            );
        }

        if (agent == null)
        {
            return;
        }

        using var dockerClient = NodeDockerClientFactory.CreateClient(agent.Node, _stringEncryptionService);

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
        catch (DockerContainerNotFoundException)
        {
            // Ignore
        }

        agent.ContainerId = null;

        await _unitOfWorkManager.Current!.SaveChangesAsync();
    }
}