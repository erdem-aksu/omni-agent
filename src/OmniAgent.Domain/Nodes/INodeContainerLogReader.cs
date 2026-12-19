using System;
using System.Threading.Tasks;

namespace OmniAgent.Nodes;

public interface INodeContainerLogReader
{
    /// <summary>
    /// Null when the agent's container does not exist on the node.
    /// </summary>
    Task<string?> ReadAsync(Node node, Guid agentId, int tail);
}