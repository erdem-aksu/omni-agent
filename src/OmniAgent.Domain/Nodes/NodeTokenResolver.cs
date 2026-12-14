using System;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;

namespace OmniAgent.Nodes;

public class NodeTokenResolver : ITransientDependency
{
    private readonly IRepository<Node, Guid> _nodeRepository;

    public NodeTokenResolver(IRepository<Node, Guid> nodeRepository)
    {
        _nodeRepository = nodeRepository;
    }

    public async Task<Node?> FindByTokenAsync(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        var tokenHash = NodeTokens.Hash(token);

        return await _nodeRepository.FindAsync(x => x.TokenHash == tokenHash && !x.IsDisabled);
    }
}