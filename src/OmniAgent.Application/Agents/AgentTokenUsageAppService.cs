using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using OmniAgent.Permissions;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Repositories;

namespace OmniAgent.Agents;

[Authorize(OmniAgentPermissions.AgentApp.Default)]
[RemoteService(Name = OmniAgentRemoteServiceConsts.RemoteClientServiceName)]
[DisableAuditing]
public class AgentTokenUsageAppService : OmniAgentAppService, IAgentTokenUsageAppService
{
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly TokenBudgetManager _tokenBudgetManager;

    public AgentTokenUsageAppService(IRepository<Agent, Guid> agentRepository, TokenBudgetManager tokenBudgetManager)
    {
        _agentRepository = agentRepository;
        _tokenBudgetManager = tokenBudgetManager;
    }

    public async Task<bool> IsAvailableForClientAsync()
    {
        var agent = await _agentRepository.GetAsync(GetCallerAgentId(), includeDetails: false);

        return await _tokenBudgetManager.IsAvailableAsync(agent.UserId);
    }

    public async Task ReportForClientAsync(long tokens)
    {
        var agent = await _agentRepository.GetAsync(GetCallerAgentId(), includeDetails: false);

        await _tokenBudgetManager.AddAsync(agent.UserId, tokens);
    }
}