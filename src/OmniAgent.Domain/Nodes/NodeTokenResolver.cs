using System;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Security.Encryption;

namespace OmniAgent.Nodes;

public class NodeTokenResolver : ITransientDependency
{
    private readonly IRepository<Node, Guid> _nodeRepository;
    private readonly IStringEncryptionService _stringEncryptionService;

    public NodeTokenResolver(IRepository<Node, Guid> nodeRepository, IStringEncryptionService stringEncryptionService)
    {
        _nodeRepository = nodeRepository;
        _stringEncryptionService = stringEncryptionService;
    }

    public async Task<Node?> FindByTokenAsync(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        if (NodeTokens.TryGetAgentId(token.Trim(), out var agentId))
        {
            return await FindByAgentTokenAsync(token, agentId);
        }

        var tokenHash = NodeTokens.Hash(token);

        return await _nodeRepository.FindAsync(x => x.TokenHash == tokenHash && !x.IsDisabled);
    }

    private async Task<Node?> FindByAgentTokenAsync(string token, Guid agentId)
    {
        var node = await _nodeRepository.FindAsync(
            x => !x.IsDisabled && x.Token != null && x.Agents.Any(a => a.Id == agentId)
        );
        var nodeToken = _stringEncryptionService.Decrypt(node?.Token);

        return node != null && !string.IsNullOrEmpty(nodeToken) && NodeTokens.IsValidAgentToken(token, nodeToken, agentId)
            ? node
            : null;
    }
}