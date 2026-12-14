using System;
using System.Threading.Tasks;

namespace OmniAgent.Nodes;

public interface INodeContainerRemover
{
    /// <summary>
    /// True only when the node's Docker daemon confirmed that the agent's container no longer exists.
    /// </summary>
    Task<bool> TryRemoveAsync(Node node, Guid agentId);
}