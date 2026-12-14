using System;
using System.Threading.Tasks;
using OmniAgent.Agents.Budget;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;

namespace OmniAgent.Agents;

public class LocalTokenBudget : ITokenBudget, ITransientDependency
{
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly TokenBudgetManager _tokenBudgetManager;

    public LocalTokenBudget(IRepository<Agent, Guid> agentRepository, TokenBudgetManager tokenBudgetManager)
    {
        _agentRepository = agentRepository;
        _tokenBudgetManager = tokenBudgetManager;
    }

    public async Task<bool> IsAvailableAsync(Guid agentId)
    {
        var agent = await _agentRepository.FindAsync(x => x.Id == agentId, includeDetails: false);

        return agent == null || await _tokenBudgetManager.IsAvailableAsync(agent.UserId);
    }

    public async Task ReportAsync(Guid agentId, long tokens)
    {
        var agent = await _agentRepository.FindAsync(x => x.Id == agentId, includeDetails: false);

        if (agent != null)
        {
            await _tokenBudgetManager.AddAsync(agent.UserId, tokens);
        }
    }
}