using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Localization;
using OmniAgent.Localization;
using OmniAgent.Sharing;
using Volo.Abp;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;

namespace OmniAgent.Agents;

public class AgentDelegationTargetResolver : IAgentDelegationTargetResolver, ITransientDependency
{
    private const string AgentTaskReceivedEventName = "AgentTaskReceived";

    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly IRepository<Automation, Guid> _automationRepository;
    private readonly AgentAccessPolicy _agentAccessPolicy;
    private readonly IStringLocalizer<OmniAgentResource> _localizer;

    public AgentDelegationTargetResolver(
        IRepository<Agent, Guid> agentRepository,
        IRepository<Automation, Guid> automationRepository,
        AgentAccessPolicy agentAccessPolicy,
        IStringLocalizer<OmniAgentResource> localizer)
    {
        _agentRepository = agentRepository;
        _automationRepository = automationRepository;
        _agentAccessPolicy = agentAccessPolicy;
        _localizer = localizer;
    }

    public async Task<Agent> ResolveTargetAsync(Guid userId, Guid targetAgentId)
    {
        var target = await _agentRepository.FindAsync(targetAgentId)
                     ?? throw new UserFriendlyException(_localizer["DelegateTargetNotFound", targetAgentId]);
        var access = await _agentAccessPolicy.GetScopeAsync(userId, ResourceCapability.Delegate);

        return access.CanAccessAll || target.UserId == userId || access.SharedAgentIds.Contains(target.Id)
            ? target
            : throw new UserFriendlyException(_localizer["DelegateTargetNotShared", target.Name]);
    }

    public Task<List<Automation>> GetTaskReceivedAutomationsAsync(Guid targetAgentId) =>
        GetEventAutomationsAsync(targetAgentId, AgentTaskReceivedEventName);

    public async Task<List<Automation>> GetEventAutomationsAsync(Guid targetAgentId, string eventName) =>
        (await _automationRepository.GetListAsync(
            x => x.IsActive
                 && x.Type == AutomationType.EventTriggered
                 && x.TriggerEventName == eventName
        )).Where(x => x.Steps.Any(s => s.TargetAgentId == targetAgentId)).ToList();

    public async Task<Agent> EnsureCanDelegateAsync(Guid userId, Guid targetAgentId)
    {
        var target = await ResolveTargetAsync(userId, targetAgentId);

        if ((await GetTaskReceivedAutomationsAsync(targetAgentId)).Count == 0)
        {
            throw new UserFriendlyException(_localizer["DelegateTargetHasNoTaskAutomation", target.Name]);
        }

        return target;
    }

    public async Task<List<Guid>> GetAllowedAgentIdsAsync(Guid userId)
    {
        var access = await _agentAccessPolicy.GetScopeAsync(userId, ResourceCapability.Delegate);

        return await _agentRepository.AsyncExecuter.ToListAsync(
            (await _agentRepository.GetQueryableAsync())
            .Where(x => access.CanAccessAll || x.UserId == userId || access.SharedAgentIds.Contains(x.Id))
            .Select(x => x.Id)
        );
    }
}