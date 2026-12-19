using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using OmniAgent.Agents;
using OmniAgent.Agents.Jobs;
using OmniAgent.BackgroundJobs;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Uow;

namespace OmniAgent.Nodes;

// An agent is moved only after its old container is confirmed removed, so it can never run on two nodes.
public class NodeAgentReassigner : ITransientDependency
{
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly INodeContainerRemover _containerRemover;
    private readonly IHangfireJobManager _hangfireJobManager;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly ILogger<NodeAgentReassigner> _logger;

    public NodeAgentReassigner(
        IRepository<Agent, Guid> agentRepository,
        INodeContainerRemover containerRemover,
        IHangfireJobManager hangfireJobManager,
        IUnitOfWorkManager unitOfWorkManager,
        ILogger<NodeAgentReassigner> logger)
    {
        _agentRepository = agentRepository;
        _containerRemover = containerRemover;
        _hangfireJobManager = hangfireJobManager;
        _unitOfWorkManager = unitOfWorkManager;
        _logger = logger;
    }

    public async Task<HashSet<Guid>> ReassignAsync(List<Node> nodes)
    {
        var moved = new HashSet<Guid>();
        var sources = nodes
            .Where(x => x.ReassignAgents && x.Kind == NodeKind.Docker && !NodePlacement.IsAvailable(x))
            .ToDictionary(x => x.Id);

        if (sources.Count == 0)
        {
            return moved;
        }

        var sourceIds = sources.Keys.ToList();
        var agentIds = await _agentRepository.AsyncExecuter.ToListAsync(
            (await _agentRepository.GetQueryableAsync()).Where(IsMovable(sourceIds)).Select(x => x.Id)
        );

        if (agentIds.Count == 0)
        {
            return moved;
        }

        var agentCounts = (await _agentRepository.GetListAsync(x => x.Status != AgentStatus.Suspended))
            .GroupBy(x => x.NodeId)
            .ToDictionary(x => x.Key, x => x.Count());

        foreach (var agentId in agentIds)
        {
            using var unitOfWork = _unitOfWorkManager.Begin(requiresNew: true);

            var agent = await _agentRepository.AsyncExecuter.FirstOrDefaultAsync(
                (await _agentRepository.WithDetailsAsync(x => x.Plugins))
                .Where(IsMovable(sourceIds))
                .Where(x => x.Id == agentId)
            );

            if (agent == null)
            {
                continue;
            }

            var requiredPlugins = NodePlacement.GetRequiredPlugins(agent.Plugins);
            var target = nodes
                .Where(
                    x => x.Kind == NodeKind.Docker
                         && !x.IsEnrolled
                         && x.TokenHash != null
                         && NodePlacement.IsAvailable(x)
                         && NodePlacement.HasCapacity(x, agentCounts.GetValueOrDefault(x.Id))
                         && NodePlacement.GetMissingTags(x, agent.RequiredTags).Count == 0
                         && NodePlacement.GetMissingPlugins(x, requiredPlugins).Count == 0
                )
                .OrderBy(x => agentCounts.GetValueOrDefault(x.Id))
                .FirstOrDefault();

            var source = sources[agent.NodeId];

            if (target == null || !await _containerRemover.TryRemoveAsync(source, agent.Id))
            {
                continue;
            }

            var shouldStart = agent.Status == AgentStatus.Running;

            agent.NodeId = target.Id;
            agent.ContainerId = null;
            agent.ClientTokenHash = null;
            agent.Status = AgentStatus.Creating;

            await _hangfireJobManager.EnqueueAsync<IAgentCreateJob>(new AgentCreateJobArgs(agent.Id, shouldStart));
            await unitOfWork.CompleteAsync();

            agentCounts[target.Id] = agentCounts.GetValueOrDefault(target.Id) + 1;
            moved.Add(agent.Id);

            _logger.LogWarning("Agent {AgentId} moved from node {SourceNodeId} to node {TargetNodeId}", agent.Id, source.Id, target.Id);
        }

        return moved;
    }

    private static Expression<Func<Agent, bool>> IsMovable(List<Guid> sourceIds) =>
        x => sourceIds.Contains(x.NodeId)
             && x.ContainerId != null
             && (x.Status == AgentStatus.Running || x.Status == AgentStatus.Stopped);
}