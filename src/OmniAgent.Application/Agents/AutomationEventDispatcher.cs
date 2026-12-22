using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;

namespace OmniAgent.Agents;

/// <summary>
/// Matches an event raised by an agent sensor or plugin to the user's event-triggered automations
/// and starts one server run per match. The agent side only reports that an event happened.
/// </summary>
public class AutomationEventDispatcher : IAutomationEventDispatcher, ITransientDependency
{
    private readonly IRepository<Automation, Guid> _automationRepository;
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly IAutomationRunStarter _runStarter;
    private readonly ILogger<AutomationEventDispatcher> _logger;

    public AutomationEventDispatcher(
        IRepository<Automation, Guid> automationRepository,
        IRepository<Agent, Guid> agentRepository,
        IAutomationRunStarter runStarter,
        ILogger<AutomationEventDispatcher> logger)
    {
        _automationRepository = automationRepository;
        _agentRepository = agentRepository;
        _runStarter = runStarter;
        _logger = logger;
    }

    public async Task<List<AutomationRun>> StartAsync(
        Guid triggeringAgentId,
        Guid ownerUserId,
        string eventName,
        Dictionary<string, string?> eventData,
        bool includeAllUserAgents,
        Guid? parentRunId = null)
    {
        if (string.IsNullOrWhiteSpace(eventName))
        {
            return [];
        }

        var userAgentIds = includeAllUserAgents
            ? (await _agentRepository.GetListAsync(x => x.UserId == ownerUserId)).Select(x => x.Id).ToHashSet()
            : [];

        userAgentIds.Add(triggeringAgentId);

        var candidates = await _automationRepository.GetListAsync(
            x => x.IsActive
                 && x.Type == AutomationType.EventTriggered
                 && x.TriggerEventName == eventName
        );

        var runs = new List<AutomationRun>();

        foreach (var automation in candidates.Where(
                     x => includeAllUserAgents
                         ? x.UserId == ownerUserId || x.Steps.Any(s => s.TargetAgentId.HasValue && userAgentIds.Contains(s.TargetAgentId.Value))
                         : x.Steps.Any(s => s.TargetAgentId == triggeringAgentId)
                 ))
        {
            if (automation.Steps.Count == 0)
            {
                _logger.LogWarning(
                    "Automation {AutomationId} was not started for event {EventName} because it has no steps",
                    automation.Id,
                    eventName
                );

                continue;
            }

            var run = await _runStarter.StartAsync(
                new AutomationRunStartInput
                {
                    Automation = automation,
                    TriggerType = AutomationType.EventTriggered,
                    TriggerEventName = eventName,
                    TriggerEventData = eventData,
                    ParentRunId = parentRunId,
                    CapacityPolicy = RunCapacityPolicy.Counted
                }
            );

            if (run != null)
            {
                runs.Add(run);
            }
        }

        return runs;
    }
}