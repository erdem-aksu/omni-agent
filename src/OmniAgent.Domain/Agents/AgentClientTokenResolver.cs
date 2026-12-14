using System;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;

namespace OmniAgent.Agents;

public class AgentClientTokenResolver : ITransientDependency
{
    private readonly IRepository<Agent, Guid> _agentRepository;

    public AgentClientTokenResolver(IRepository<Agent, Guid> agentRepository)
    {
        _agentRepository = agentRepository;
    }

    public async Task<Agent?> FindByTokenAsync(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        var tokenHash = AgentClientTokens.Hash(token);

        return await _agentRepository.FindAsync(x => x.ClientTokenHash == tokenHash);
    }
}