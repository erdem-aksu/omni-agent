using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Localization;
using OmniAgent.Agents.Plugins;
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
    private readonly IRepository<AgentPlugin, Guid> _agentPluginRepository;
    private readonly IRepository<Automation, Guid> _automationRepository;
    private readonly AgentAccessPolicy _agentAccessPolicy;
    private readonly AgentPluginManager _agentPluginManager;
    private readonly IStringLocalizer<OmniAgentResource> _localizer;

    public AgentDelegationTargetResolver(
        IRepository<Agent, Guid> agentRepository,
        IRepository<AgentPlugin, Guid> agentPluginRepository,
        IRepository<Automation, Guid> automationRepository,
        AgentAccessPolicy agentAccessPolicy,
        AgentPluginManager agentPluginManager,
        IStringLocalizer<OmniAgentResource> localizer)
    {
        _agentPluginManager = agentPluginManager;
        _agentRepository = agentRepository;
        _agentPluginRepository = agentPluginRepository;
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

    public Task<List<AutomationRunStartInput>> GetTaskReceivedRunInputsAsync(Guid targetAgentId) =>
        GetEventRunInputsAsync(targetAgentId, AgentTaskReceivedEventName);

    public async Task<List<AutomationRunStartInput>> GetEventRunInputsAsync(Guid targetAgentId, string eventName)
    {
        var automations = (await _automationRepository.GetListAsync(
            x => x.IsActive
                 && x.Type == AutomationType.EventTriggered
                 && x.TriggerEventName == eventName
        )).Where(x => x.Steps.Any(s => s.TargetAgentId == targetAgentId)).ToList();

        if (automations.Count > 0)
        {
            return automations.Select(x => new AutomationRunStartInput { Automation = x }).ToList();
        }

        if (_agentPluginManager.FindEvent(eventName) is not { } owner
            || owner.Event.CreateBuiltInTemplate is not { } createTemplate
            || await _agentRepository.FindAsync(targetAgentId) is not { } target
            || !await IsPluginEnabledAsync(targetAgentId, owner.Plugin.Name))
        {
            return [];
        }

        return [new AutomationRunStartInput { Template = createTemplate(target.Id), OwnerUserId = target.UserId }];
    }

    public async Task<Agent> EnsureCanDelegateAsync(Guid userId, Guid targetAgentId)
    {
        var target = await ResolveTargetAsync(userId, targetAgentId);

        if ((await GetTaskReceivedRunInputsAsync(targetAgentId)).Count == 0)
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

    private Task<bool> IsPluginEnabledAsync(Guid agentId, string pluginName) =>
        _agentPluginRepository.AnyAsync(x => x.AgentId == agentId && x.IsEnabled && x.PluginName == pluginName);
}