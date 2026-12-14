using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using OmniAgent.Agents;
using OmniAgent.Emailing;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Timing;

namespace OmniAgent.Nodes;

public class NodeOfflineMonitor : ITransientDependency
{
    private readonly IWorkflowEmailer _workflowEmailer;
    private readonly IClock _clock;
    private readonly ILogger<NodeOfflineMonitor> _logger;

    public NodeOfflineMonitor(IWorkflowEmailer workflowEmailer, IClock clock, ILogger<NodeOfflineMonitor> logger)
    {
        _workflowEmailer = workflowEmailer;
        _clock = clock;
        _logger = logger;
    }

    // A silent node is only offline when an agent on it should be reporting; an idle node sends no heartbeats.
    public async Task<bool> MarkOfflineAsync(List<Node> nodes, List<Agent> agents)
    {
        var now = _clock.Now;
        var staleBefore = now.AddSeconds(-NodeConsts.OfflineThresholdSeconds);
        var expectedNodeIds = agents
            .Where(x => x.Status == AgentStatus.Running && (x.LastModificationTime ?? x.CreationTime) < staleBefore)
            .Select(x => x.NodeId)
            .ToHashSet();
        var changed = false;

        foreach (var node in nodes)
        {
            if (node.IsDisabled
                || node.OfflineSinceUtc != null
                || node.LastHeartbeatAtUtc == null
                || node.LastHeartbeatAtUtc >= staleBefore
                || !expectedNodeIds.Contains(node.Id))
            {
                continue;
            }

            node.OfflineSinceUtc = now;
            changed = true;

            _logger.LogWarning(
                "Node {NodeName} ({NodeId}) is offline, last heartbeat {LastHeartbeat}",
                node.Name,
                node.Id,
                node.LastHeartbeatAtUtc
            );

            try
            {
                await _workflowEmailer.SendNodeOfflineAsync(node.Name, node.LastHeartbeatAtUtc.Value);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to queue the offline alert for node {NodeId}", node.Id);
            }
        }

        return changed;
    }
}