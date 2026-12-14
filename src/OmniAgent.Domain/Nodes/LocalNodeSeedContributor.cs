using System;
using System.Threading.Tasks;
using OmniAgent.Agents.Jobs;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;

namespace OmniAgent.Nodes;

public class LocalNodeSeedContributor : IDataSeedContributor, ITransientDependency
{
    private readonly IRepository<Node, Guid> _nodeRepository;
    private readonly LocalAgentLauncher _localAgentLauncher;
    private readonly IDataFilter<ISoftDelete> _softDeleteFilter;
    private readonly IGuidGenerator _guidGenerator;

    public LocalNodeSeedContributor(
        IRepository<Node, Guid> nodeRepository,
        LocalAgentLauncher localAgentLauncher,
        IDataFilter<ISoftDelete> softDeleteFilter,
        IGuidGenerator guidGenerator)
    {
        _nodeRepository = nodeRepository;
        _localAgentLauncher = localAgentLauncher;
        _softDeleteFilter = softDeleteFilter;
        _guidGenerator = guidGenerator;
    }

    public async Task SeedAsync(DataSeedContext context)
    {
        if (!_localAgentLauncher.CanLaunch)
        {
            return;
        }

        // A node the administrator deleted must not come back on the next start.
        using (_softDeleteFilter.Disable())
        {
            if (await _nodeRepository.GetCountAsync() > 0)
            {
                return;
            }
        }

        await _nodeRepository.InsertAsync(
            new Node(_guidGenerator.Create()) { Name = "Local", Kind = NodeKind.LocalWorker },
            autoSave: true
        );
    }
}