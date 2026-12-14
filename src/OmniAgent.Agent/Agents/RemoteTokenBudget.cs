using System;
using System.Threading.Tasks;
using OmniAgent.Agents;
using OmniAgent.Agents.Budget;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agent.Agents;

// The server takes the agent from the client token, so the id is not sent.
public class RemoteTokenBudget : ITokenBudget, ITransientDependency
{
    private readonly IAgentTokenUsageAppService _tokenUsageAppService;

    public RemoteTokenBudget(IAgentTokenUsageAppService tokenUsageAppService)
    {
        _tokenUsageAppService = tokenUsageAppService;
    }

    public Task<bool> IsAvailableAsync(Guid agentId) => _tokenUsageAppService.IsAvailableForClientAsync();

    public Task ReportAsync(Guid agentId, long tokens) => _tokenUsageAppService.ReportForClientAsync(tokens);
}