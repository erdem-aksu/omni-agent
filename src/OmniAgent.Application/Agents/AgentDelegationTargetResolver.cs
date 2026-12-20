using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Localization;
using OmniAgent.Localization;
using OmniAgent.Permissions;
using Volo.Abp;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;

namespace OmniAgent.Agents;

public class AgentDelegationTargetResolver : IAgentDelegationTargetResolver, ITransientDependency
{
    private const string AgentTaskReceivedEventName = "AgentTaskReceived";

    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly IRepository<Automation, Guid> _automationRepository;
    private readonly AgentShareAccessChecker _agentShareAccessChecker;
    private readonly IAuthorizationService _authorizationService;
    private readonly IStringLocalizer<OmniAgentResource> _localizer;

    public AgentDelegationTargetResolver(
        IRepository<Agent, Guid> agentRepository,
        IRepository<Automation, Guid> automationRepository,
        AgentShareAccessChecker agentShareAccessChecker,
        IAuthorizationService authorizationService,
        IStringLocalizer<OmniAgentResource> localizer)
    {
        _agentRepository = agentRepository;
        _automationRepository = automationRepository;
        _agentShareAccessChecker = agentShareAccessChecker;
        _authorizationService = authorizationService;
        _localizer = localizer;
    }

    public async Task<Agent> ResolveTargetAsync(Guid userId, Guid targetAgentId)
    {
        var target = await _agentRepository.FindAsync(targetAgentId)
                     ?? throw new UserFriendlyException(_localizer["DelegateTargetNotFound", targetAgentId]);

        if (target.UserId == userId
            || await _authorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Upsert))
        {
            return target;
        }

        var canRunShared = await _authorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.TriggerShared);
        var sharedAgentIds = canRunShared ? await _agentShareAccessChecker.GetSharedAgentIdsAsync(userId) : [];

        return sharedAgentIds.Contains(target.Id)
            ? target
            : throw new UserFriendlyException(_localizer["DelegateTargetNotShared", target.Name]);
    }

    public async Task<List<Automation>> GetTaskReceivedAutomationsAsync(Guid targetAgentId) =>
        await _automationRepository.GetListAsync(
            x => x.AgentId == targetAgentId
                 && x.IsActive
                 && x.Type == AutomationType.EventTriggered
                 && x.TriggerEventName == AgentTaskReceivedEventName
        );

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
        if (await _authorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Upsert))
        {
            return await _agentRepository.AsyncExecuter.ToListAsync(
                (await _agentRepository.GetQueryableAsync()).Select(x => x.Id)
            );
        }

        var allowedAgentIds = await _agentRepository.AsyncExecuter.ToListAsync(
            (await _agentRepository.GetQueryableAsync()).Where(x => x.UserId == userId).Select(x => x.Id)
        );

        if (!await _authorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.TriggerShared))
        {
            return allowedAgentIds;
        }

        allowedAgentIds.AddRange((await _agentShareAccessChecker.GetSharedAgentIdsAsync(userId)).Except(allowedAgentIds));

        return allowedAgentIds;
    }
}