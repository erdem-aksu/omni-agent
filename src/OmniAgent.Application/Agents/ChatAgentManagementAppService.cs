using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;

namespace OmniAgent.Agents;

public class ChatAgentManagementAppService : OmniAgentAppService, IChatAgentManagementAppService
{
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly IRepository<Automation, Guid> _agentAutomationRepository;
    private readonly IRepository<AgentPlugin, Guid> _agentPluginRepository;
    private readonly IRepository<AgentLog, Guid> _agentLogRepository;
    private readonly IRepository<AgentModelProvider, Guid> _agentModelProviderRepository;
    private readonly AgentModelProviderManager _agentModelProviderManager;

    public ChatAgentManagementAppService(
        IRepository<Agent, Guid> agentRepository,
        IRepository<Automation, Guid> agentAutomationRepository,
        IRepository<AgentPlugin, Guid> agentPluginRepository,
        IRepository<AgentLog, Guid> agentLogRepository,
        IRepository<AgentModelProvider, Guid> agentModelProviderRepository,
        AgentModelProviderManager agentModelProviderManager)
    {
        _agentRepository = agentRepository;
        _agentAutomationRepository = agentAutomationRepository;
        _agentPluginRepository = agentPluginRepository;
        _agentLogRepository = agentLogRepository;
        _agentModelProviderRepository = agentModelProviderRepository;
        _agentModelProviderManager = agentModelProviderManager;
    }

    public async Task<List<ManagedAgentSummaryDto>> ListAgentsAsync(Guid userId)
    {
        var agents = await _agentRepository.GetListAsync(x => x.UserId == userId);
        var agentIds = agents.Select(x => x.Id).ToList();

        var plugins = await _agentPluginRepository.GetListAsync(x => agentIds.Contains(x.AgentId));
        var automations = (await _agentAutomationRepository.GetListAsync())
            .Where(x => x.GetTargetAgentIds().Any(agentIds.Contains))
            .ToList();
        var lastLogs = await GetLastLogsAsync(agentIds);

        return agents
            .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .Select(agent => MapToSummary(
                agent,
                plugins.Where(x => x.AgentId == agent.Id).ToList(),
                automations.Where(x => x.GetTargetAgentIds().Contains(agent.Id)).ToList(),
                lastLogs.GetValueOrDefault(agent.Id)))
            .ToList();
    }

    public async Task<ManagedAgentSummaryDto> GetAgentAsync(Guid userId, string agentReference)
    {
        var agent = await ResolveAgentAsync(userId, agentReference);

        var plugins = await _agentPluginRepository.GetListAsync(x => x.AgentId == agent.Id);
        var automations = (await _agentAutomationRepository.GetListAsync())
            .Where(x => x.GetTargetAgentIds().Contains(agent.Id))
            .ToList();
        var lastLogs = await GetLastLogsAsync([agent.Id]);

        return MapToSummary(agent, plugins, automations, lastLogs.GetValueOrDefault(agent.Id));
    }

    public async Task<Guid> ResolveAgentIdAsync(Guid userId, string agentReference)
    {
        var agent = await ResolveAgentAsync(userId, agentReference);

        return agent.Id;
    }

    public async Task<List<ManagedAutomationSummaryDto>> ListAutomationsAsync(Guid userId, string? agentReference)
    {
        var agents = await _agentRepository.GetListAsync(x => x.UserId == userId);
        var agentNames = agents.ToDictionary(x => x.Id, x => x.Name);

        var automations = await _agentAutomationRepository.GetListAsync(x => x.UserId == userId);

        if (!string.IsNullOrWhiteSpace(agentReference))
        {
            var agent = await ResolveAgentAsync(userId, agentReference);
            automations = automations.Where(x => x.GetTargetAgentIds().Contains(agent.Id)).ToList();
        }

        var targetAgentIds = automations.SelectMany(x => x.GetTargetAgentIds()).Distinct().ToList();
        var targetAgentNames = targetAgentIds.Count == 0
            ? agentNames
            : (await _agentRepository.GetListAsync(x => targetAgentIds.Contains(x.Id))).ToDictionary(x => x.Id, x => x.Name);

        return automations
            .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .Select(automation => new ManagedAutomationSummaryDto
            {
                Id = automation.Id,
                UserId = automation.UserId,
                Name = automation.Name,
                Description = Truncate(automation.Description, 300),
                Type = automation.Type,
                IsActive = automation.IsActive,
                IsSystem = automation.IsSystem,
                Status = automation.Status,
                Cron = automation.Cron,
                TriggerEventName = automation.TriggerEventName,
                StepCount = automation.Steps.Count,
                LastExecution = automation.LastExecution,
                NextExecution = automation.NextExecution,
                TargetAgents = automation.GetTargetAgentIds()
                    .Select(id => new AutomationTargetAgentDto { Id = id, Name = targetAgentNames.GetValueOrDefault(id, id.ToString()) })
                    .ToList()
            })
            .ToList();
    }

    public async Task<List<ManagedLogEntryDto>> GetRecentLogsAsync(Guid userId, string agentReference, int take, bool onlyErrors)
    {
        var agent = await ResolveAgentAsync(userId, agentReference);
        var clampedTake = Math.Clamp(take, 1, 50);

        var logs = await GetLogsAsync([agent.Id], clampedTake, onlyErrors);

        return logs.Select(log => new ManagedLogEntryDto
        {
            AgentId = agent.Id,
            CreationTime = log.CreationTime,
            Message = Truncate(log.Message, 500) ?? string.Empty
        }).ToList();
    }

    public async Task<List<ManagedModelProviderSummaryDto>> ListModelProvidersAsync()
    {
        var result = _agentModelProviderManager.GetAllDefinitions()
            .Select(definition => new ManagedModelProviderSummaryDto
            {
                Id = definition.Id,
                DisplayName = definition.DisplayName.Localize(StringLocalizerFactory).Value,
                Modalities = definition.Modalities,
                IsEnabled = definition.IsEnabled,
                IsDbDefined = definition.IsDbDefined,
                SupportsFunctionCalling = definition.SupportsFunctionCalling,
                SupportsStreaming = definition.SupportsStreaming
            })
            .ToList();

        var dbProviders = await _agentModelProviderRepository.GetListAsync();

        result.AddRange(dbProviders.Select(provider => new ManagedModelProviderSummaryDto
        {
            Id = provider.Slug,
            DisplayName = provider.DisplayName ?? provider.Slug,
            Modalities = provider.Modalities,
            IsEnabled = provider.IsEnabled,
            IsDbDefined = true,
            SupportsFunctionCalling = provider.SupportsFunctionCalling,
            SupportsStreaming = provider.SupportsStreaming
        }));

        return result.OrderBy(x => x.DisplayName, StringComparer.OrdinalIgnoreCase).ToList();
    }

    internal async Task<Agent> ResolveAgentAsync(Guid userId, string agentReference)
    {
        if (string.IsNullOrWhiteSpace(agentReference))
        {
            throw new UserFriendlyException(L["ChatManagementAgentReferenceRequired"]);
        }

        var reference = agentReference.Trim();
        var agents = await _agentRepository.GetListAsync(x => x.UserId == userId);

        if (Guid.TryParse(reference, out var agentId))
        {
            var byId = agents.FirstOrDefault(x => x.Id == agentId);

            if (byId != null)
            {
                return byId;
            }
        }

        var exact = agents.FirstOrDefault(x => string.Equals(x.Name, reference, StringComparison.OrdinalIgnoreCase));

        if (exact != null)
        {
            return exact;
        }

        var matches = agents
            .Where(x => x.Name.Contains(reference, StringComparison.OrdinalIgnoreCase))
            .ToList();

        return matches.Count switch
        {
            1 => matches[0],
            > 1 => throw new UserFriendlyException(L["ChatManagementAgentAmbiguous", reference, string.Join(", ", matches.Select(x => x.Name))]),
            _ => throw new UserFriendlyException(L["ChatManagementAgentNotFound", reference])
        };
    }

    private async Task<Dictionary<Guid, AgentLog>> GetLastLogsAsync(List<Guid> agentIds)
    {
        if (agentIds.Count == 0)
        {
            return [];
        }

        var logs = await AsyncExecuter.ToListAsync(
            (await _agentLogRepository.GetQueryableAsync())
            .Where(x => agentIds.Contains(x.AgentId))
            .GroupBy(x => x.AgentId)
            .Select(group => group.OrderByDescending(x => x.CreationTime).First()));

        return logs.ToDictionary(x => x.AgentId);
    }

    private async Task<List<AgentLog>> GetLogsAsync(List<Guid> agentIds, int take, bool onlyErrors) =>
        await AsyncExecuter.ToListAsync(
            (await _agentLogRepository.GetQueryableAsync())
            .Where(x => agentIds.Contains(x.AgentId))
            .WhereIf(
                onlyErrors,
                x => x.Message.ToLower().Contains("error")
                     || x.Message.ToLower().Contains("fail")
                     || x.Message.ToLower().Contains("exception"))
            .OrderByDescending(x => x.CreationTime)
            .Take(Math.Clamp(take, 1, 200)));

    private static ManagedAgentSummaryDto MapToSummary(
        Agent agent,
        List<AgentPlugin> plugins,
        List<Automation> automations,
        AgentLog? lastLog) =>
        new()
        {
            Id = agent.Id,
            Name = agent.Name,
            Description = Truncate(agent.Description, 300),
            Status = agent.Status,
            Version = agent.Version,
            ModelProviderType = agent.ModelConfig.Type,
            Model = agent.ModelConfig.Model,
            WebChatEnabled = plugins.Any(p => p.PluginName == "WebChat" && p.IsEnabled),
            EnabledPlugins = plugins.Where(p => p.IsEnabled).Select(p => p.PluginName).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList(),
            AutomationsTotal = automations.Count,
            AutomationsActive = automations.Count(x => x.IsActive),
            RunningAutomationName = automations.FirstOrDefault(x => x.Status == AutomationStatus.InProgress)?.Name,
            LastLogMessage = lastLog == null ? null : Truncate(lastLog.Message, 300),
            LastLogTimeUtc = lastLog?.CreationTime
        };

    private static string? Truncate(string? value, int maxLength) =>
        value == null || value.Length <= maxLength ? value : value[..maxLength].Trim();
}