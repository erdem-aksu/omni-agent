using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using OmniAgent.Agents;
using OmniAgent.Permissions;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Users;

namespace OmniAgent.Reports;

public class ReportAppService : OmniAgentAppService, IReportAppService
{
    private readonly IRepository<Agent, Guid> _agentRepository;

    private readonly TokenBudgetManager _tokenBudgetManager;

    public ReportAppService(IRepository<Agent, Guid> agentRepository, TokenBudgetManager tokenBudgetManager)
    {
        _tokenBudgetManager = tokenBudgetManager;
        _agentRepository = agentRepository;
    }

    [Authorize]
    [RemoteService(AllowedNames = [OmniAgentRemoteServiceConsts.RemoteServiceName, OmniAgentRemoteServiceConsts.RemotePublicServiceName])]
    public async Task<AgentStatisticsDto> GetAgentStatisticsAsync()
    {
        var hasPermission = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Default);
        var userId = CurrentUser.GetId();

        var report = await AsyncExecuter.FirstOrDefaultAsync(
            (await _agentRepository.GetQueryableAsync())
            .Where(x => hasPermission || x.UserId == userId)
            .GroupBy(_ => 1)
            .Select(
                x => new AgentStatisticsDto
                {
                    TotalAgents = x.Count(),
                    DraftAgents = x.Count(a => a.Status == AgentStatus.Draft),
                    RunningAgents = x.Count(a => a.Status == AgentStatus.Running),
                    ErrorAgents = x.Count(a => a.Status == AgentStatus.Error)
                }
            )
        ) ?? new AgentStatisticsDto();

        return report;
    }

    [Authorize]
    [RemoteService(AllowedNames = [OmniAgentRemoteServiceConsts.RemoteServiceName, OmniAgentRemoteServiceConsts.RemotePublicServiceName])]
    public async Task<TokenUsageDto> GetMyTokenUsageAsync()
    {
        var userId = CurrentUser.GetId();

        return new TokenUsageDto
        {
            Used = await _tokenBudgetManager.GetUsedAsync(userId),
            Limit = await _tokenBudgetManager.GetLimitAsync(userId)
        };
    }
}