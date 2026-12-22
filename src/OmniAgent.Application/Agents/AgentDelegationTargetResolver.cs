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
    private const string AgentMessageReceivedEventName = "AgentMessageReceived";
    private const string AgentMessagingPluginName = "AgentMessaging";

    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly IRepository<AgentPlugin, Guid> _agentPluginRepository;
    private readonly IRepository<Automation, Guid> _automationRepository;
    private readonly AgentAccessPolicy _agentAccessPolicy;
    private readonly IStringLocalizer<OmniAgentResource> _localizer;

    public AgentDelegationTargetResolver(
        IRepository<Agent, Guid> agentRepository,
        IRepository<AgentPlugin, Guid> agentPluginRepository,
        IRepository<Automation, Guid> automationRepository,
        AgentAccessPolicy agentAccessPolicy,
        IStringLocalizer<OmniAgentResource> localizer)
    {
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

        var target = await _agentRepository.FindAsync(targetAgentId);

        if (target is null || !await IsAgentMessagingEnabledAsync(targetAgentId))
        {
            return [];
        }

        return CreateBuiltInTemplate(target, eventName) is { } template
            ? [new AutomationRunStartInput { Template = template, OwnerUserId = target.UserId }]
            : [];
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

    private Task<bool> IsAgentMessagingEnabledAsync(Guid agentId) =>
        _agentPluginRepository.AnyAsync(
            x => x.AgentId == agentId && x.IsEnabled && x.PluginName == AgentMessagingPluginName
        );

    private static AutomationTemplate? CreateBuiltInTemplate(Agent target, string eventName) => eventName switch
    {
        AgentTaskReceivedEventName => CreateBuiltInTemplate(
            target,
            "agent-task",
            "Agent task",
            "Carry out the task in the event data field TaskText; extra input is in ContextJson. Reply with the result only, in plain text. The agent that sent the task receives your reply as the result."
        ),
        AgentMessageReceivedEventName => CreateBuiltInTemplate(
            target,
            "agent-message",
            "Agent message",
            "Read the message in the event data field TaskText, sent by the agent named in FromAgentName. If it asks for something, answer briefly in plain text."
        ),
        _ => null
    };

    private static AutomationTemplate CreateBuiltInTemplate(
        Agent target,
        string key,
        string name,
        string stepDescription) =>
        new()
        {
            Key = key,
            Name = name,
            StepMode = StepExecutionMode.Sequential,
            Steps =
            [
                new AutomationStep
                {
                    Order = 1,
                    TargetAgentId = target.Id,
                    Name = name,
                    Description = stepDescription,
                    ExecutionType = AutomationStepExecutionType.AIAssisted
                }
            ]
        };
}