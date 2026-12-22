using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using OmniAgent.Agents;
using OmniAgent.Agents.Plugins;
using OmniAgent.Data;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;

namespace OmniAgent.Chats;

public class ChatPendingActionAppService : OmniAgentAppService, IChatPendingActionAppService
{
    private const int PendingTimeoutMinutes = 30;
    private const int MaxSteps = 20;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    private readonly IRepository<ChatPendingAction, Guid> _pendingActionRepository;
    private readonly IRepository<ChatSession, Guid> _chatSessionRepository;
    private readonly IRepository<ChatSessionParticipant, Guid> _chatSessionParticipantRepository;
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly IAgentAppService _agentAppService;
    private readonly IAutomationAppService _agentAutomationAppService;
    private readonly AgentPluginManager _agentPluginManager;

    public ChatPendingActionAppService(
        IRepository<ChatPendingAction, Guid> pendingActionRepository,
        IRepository<ChatSession, Guid> chatSessionRepository,
        IRepository<ChatSessionParticipant, Guid> chatSessionParticipantRepository,
        IRepository<Agent, Guid> agentRepository,
        IAgentAppService agentAppService,
        IAutomationAppService agentAutomationAppService,
        AgentPluginManager agentPluginManager)
    {
        _pendingActionRepository = pendingActionRepository;
        _chatSessionRepository = chatSessionRepository;
        _chatSessionParticipantRepository = chatSessionParticipantRepository;
        _agentRepository = agentRepository;
        _agentAppService = agentAppService;
        _agentAutomationAppService = agentAutomationAppService;
        _agentPluginManager = agentPluginManager;
    }

    public async Task<ChatPendingActionDto> CreateAsync(Guid userId, CreateChatPendingActionDto input)
    {
        if (!ChatPendingActionTypes.All.Contains(input.ActionType))
        {
            throw new UserFriendlyException(L["ChatPendingActionUnknownType", input.ActionType]);
        }

        if (string.IsNullOrWhiteSpace(input.Title))
        {
            throw new UserFriendlyException(L["Validation:Required", L["ChatPendingAction"]]);
        }

        ParseParametersObject(input.ParametersJson);

        var session = await _chatSessionRepository.GetAsync(
            x => x.Id == input.ChatSessionId && x.UserId == userId);

        var isSessionAgent = session.AgentId == input.RequestedByAgentId;
        var isParticipant = await _chatSessionParticipantRepository.AnyAsync(
            x => x.ChatSessionId == session.Id && x.AgentId == input.RequestedByAgentId);

        if (!isSessionAgent && !isParticipant)
        {
            throw new UserFriendlyException(L["ChatSessionAgentNotParticipant"]);
        }

        var entity = new ChatPendingAction(GuidGenerator.Create())
        {
            ChatSessionId = session.Id,
            RequestedByAgentId = input.RequestedByAgentId,
            OwnerUserId = userId,
            ActionType = input.ActionType,
            Title = input.Title.Trim(),
            ParametersJson = input.ParametersJson,
            Status = ChatPendingActionStatus.Pending,
            ExpiresAtUtc = DateTime.UtcNow.AddMinutes(PendingTimeoutMinutes)
        };

        await _pendingActionRepository.InsertAsync(entity, autoSave: true);

        return await MapToDtoAsync(entity);
    }

    public async Task<ChatPendingActionDto> GetAsync(Guid userId, Guid actionId)
    {
        var entity = await GetOwnedActionAsync(userId, actionId);
        await ExpireIfNeededAsync(entity);

        return await MapToDtoAsync(entity);
    }

    public async Task<List<ChatPendingActionDto>> GetBySessionAsync(Guid userId, Guid chatSessionId)
    {
        var actions = await _pendingActionRepository.GetListAsync(
            x => x.ChatSessionId == chatSessionId && x.OwnerUserId == userId);
        var recent = actions.OrderByDescending(x => x.CreationTime).Take(20).ToList();
        var agentNames = await GetAgentNamesAsync(recent.Select(x => x.RequestedByAgentId));

        var result = new List<ChatPendingActionDto>();

        foreach (var action in recent)
        {
            await ExpireIfNeededAsync(action);
            result.Add(MapToDto(action, agentNames.GetValueOrDefault(action.RequestedByAgentId)));
        }

        return result;
    }

    public async Task<ChatPendingActionDto> ExecuteAsync(Guid userId, Guid actionId)
    {
        var entity = await GetOwnedActionAsync(userId, actionId);

        if (entity.Status != ChatPendingActionStatus.Pending)
        {
            return await MapToDtoAsync(entity);
        }

        if (await ExpireIfNeededAsync(entity))
        {
            throw new UserFriendlyException(L["ChatPendingActionExpired"]);
        }

        try
        {
            var parameters = ParseParametersObject(entity.ParametersJson);
            entity.ResultMessage = await ExecuteActionAsync(entity.ActionType, parameters);
            entity.Status = ChatPendingActionStatus.Executed;
        }
        catch (Exception ex)
        {
            entity.Status = ChatPendingActionStatus.Failed;
            entity.ErrorMessage = ex.Message;
        }

        entity.ExecutedAtUtc = DateTime.UtcNow;
        await _pendingActionRepository.UpdateAsync(entity, autoSave: true);

        return await MapToDtoAsync(entity);
    }

    public async Task<ChatPendingActionDto> CancelAsync(Guid userId, Guid actionId)
    {
        var entity = await GetOwnedActionAsync(userId, actionId);

        if (entity.Status == ChatPendingActionStatus.Pending)
        {
            entity.Status = ChatPendingActionStatus.Cancelled;
            entity.ExecutedAtUtc = DateTime.UtcNow;
            await _pendingActionRepository.UpdateAsync(entity, autoSave: true);
        }

        return await MapToDtoAsync(entity);
    }

    private async Task<string> ExecuteActionAsync(string actionType, JsonElement parameters) => actionType switch
    {
        ChatPendingActionTypes.StartAgent => await StartAgentAsync(parameters),
        ChatPendingActionTypes.StopAgent => await StopAgentAsync(parameters),
        ChatPendingActionTypes.UpgradeAgent => await UpgradeAgentAsync(parameters),
        ChatPendingActionTypes.DeleteAgent => await DeleteAgentAsync(parameters),
        ChatPendingActionTypes.TriggerManualAutomation => await TriggerManualAutomationAsync(parameters),
        ChatPendingActionTypes.SetAutomationActive => await SetAutomationActiveAsync(parameters),
        ChatPendingActionTypes.SetPluginEnabled => await SetPluginEnabledAsync(parameters),
        ChatPendingActionTypes.CreateAutomation => await CreateAutomationAsync(parameters),
        ChatPendingActionTypes.UpdateAutomation => await UpdateAutomationAsync(parameters),
        ChatPendingActionTypes.DeleteAutomation => await DeleteAutomationAsync(parameters),
        ChatPendingActionTypes.CreateAgent => await CreateAgentAsync(parameters),
        _ => throw new UserFriendlyException(L["ChatPendingActionUnknownType", actionType])
    };

    private async Task<string> StartAgentAsync(JsonElement parameters)
    {
        var agentId = GetRequiredGuid(parameters, "agentId");
        await _agentAppService.StartAgentAsync(agentId);

        return L["ChatPendingActionAgentStartQueued", await GetAgentNameAsync(agentId)];
    }

    private async Task<string> StopAgentAsync(JsonElement parameters)
    {
        var agentId = GetRequiredGuid(parameters, "agentId");
        await _agentAppService.StopAgentAsync(agentId);

        return L["ChatPendingActionAgentStopQueued", await GetAgentNameAsync(agentId)];
    }

    private async Task<string> UpgradeAgentAsync(JsonElement parameters)
    {
        var agentId = GetRequiredGuid(parameters, "agentId");
        await _agentAppService.UpgradeAgentVersionAsync(agentId);

        return L["ChatPendingActionAgentUpgradeQueued", await GetAgentNameAsync(agentId)];
    }

    private async Task<string> DeleteAgentAsync(JsonElement parameters)
    {
        var agentId = GetRequiredGuid(parameters, "agentId");
        var agentName = await GetAgentNameAsync(agentId);
        await _agentAppService.DeleteAsync(agentId);

        return L["ChatPendingActionAgentDeleted", agentName];
    }

    private async Task<string> TriggerManualAutomationAsync(JsonElement parameters)
    {
        var automationId = GetRequiredGuid(parameters, "automationId");
        var automationParameters = new List<NameValueDto>();

        if (parameters.TryGetProperty("parameters", out var parametersElement) && parametersElement.ValueKind == JsonValueKind.Array)
        {
            automationParameters = JsonSerializer.Deserialize<List<NameValueDto>>(parametersElement.GetRawText(), JsonOptions) ?? [];
        }

        await _agentAutomationAppService.TriggerManualAutomationAsync(new TriggerManualAutomationRequestDto
        {
            AutomationId = automationId,
            Parameters = automationParameters
        });

        return L["ChatPendingActionAutomationTriggered"];
    }

    private async Task<string> SetAutomationActiveAsync(JsonElement parameters)
    {
        var automationId = GetRequiredGuid(parameters, "automationId");
        var isActive = GetBool(parameters, "isActive", true);

        var automation = await _agentAutomationAppService.GetForEditAsync(automationId);
        automation.IsActive = isActive;

        await _agentAutomationAppService.SaveAsync(new AutomationSaveDto { Automation = automation });

        return L["ChatPendingActionAutomationActiveUpdated", automation.Name, isActive ? "active" : "inactive"];
    }

    private async Task<string> SetPluginEnabledAsync(JsonElement parameters)
    {
        var agentId = GetRequiredGuid(parameters, "agentId");
        var pluginName = GetRequiredString(parameters, "pluginName");
        var isEnabled = GetBool(parameters, "isEnabled", true);

        var definition = _agentPluginManager.GetPluginDefinition(pluginName)
            ?? throw new UserFriendlyException(L["ChatPendingActionUnknownPlugin", pluginName]);

        var agent = await _agentAppService.GetAsync(agentId);
        var upsert = MapAgentToUpsert(agent);
        var plugin = upsert.Plugins.FirstOrDefault(x => x.PluginName == pluginName);

        if (plugin == null)
        {
            upsert.Plugins.Add(new AgentPluginUpsertDto
            {
                PluginName = definition.Name,
                IsEnabled = isEnabled,
                Configuration = new AgentPluginConfigurationDictionary()
            });
        }
        else
        {
            plugin.IsEnabled = isEnabled;
        }

        await _agentAppService.UpsertAsync(upsert);

        return L["ChatPendingActionPluginUpdated", pluginName, isEnabled ? "enabled" : "disabled", agent.Name];
    }

    private async Task<string> CreateAutomationAsync(JsonElement parameters)
    {
        var agentId = GetRequiredGuid(parameters, "agentId");
        var name = GetRequiredString(parameters, "name");
        var description = GetOptionalString(parameters, "description") ?? name;
        var automationType = ParseEnum(GetOptionalString(parameters, "automationType"), AutomationType.Manual);
        var cron = GetOptionalString(parameters, "cron");
        var triggerEventName = GetOptionalString(parameters, "triggerEventName");

        var agent = await _agentAppService.GetAsync(agentId);

        List<AutomationStepUpsertDto> steps;

        if (parameters.TryGetProperty("steps", out var stepsElement) && stepsElement.ValueKind == JsonValueKind.Array)
        {
            steps = JsonSerializer.Deserialize<List<AutomationStepUpsertDto>>(stepsElement.GetRawText(), JsonOptions) ?? [];
            ValidateSteps(steps);
        }
        else
        {
            var stepMode = ParseEnum(GetOptionalString(parameters, "stepMode"), StepExecutionMode.Sequential);
            var generated = await _agentAutomationAppService.GenerateStepsWithAiAsync(new AutomationGenerateStepsDto
            {
                Id = agent.Id,
                Name = name,
                Description = description,
                ModelConfig = MapModelConfig(agent.ModelConfig),
                Plugins = agent.Plugins.Select(x => new AgentPluginUpsertDto
                {
                    Id = x.Id,
                    ConcurrencyStamp = x.ConcurrencyStamp,
                    PluginName = x.PluginName,
                    IsEnabled = x.IsEnabled,
                    Configuration = new AgentPluginConfigurationDictionary()
                }).ToList(),
                AutomationDescription = description,
                AutomationType = automationType,
                StepMode = stepMode,
                TriggerEventName = triggerEventName
            });

            steps = generated.Steps.Select(MapStepToUpsert).ToList();
            ValidateSteps(steps);
        }

        foreach (var step in steps.Where(
                     x => x.TargetAgentId == null && AutomationStepTargetRules.RequiresTargetAgent(x.ExecutionType, x.LoopEndOrder)
                 ))
        {
            step.TargetAgentId = agent.Id;
        }

        await _agentAutomationAppService.SaveAsync(
            new AutomationSaveDto
            {
                Automation = new AutomationUpsertDto
                {
                    Name = name,
                    Description = description,
                    Type = automationType,
                    Cron = automationType == AutomationType.Scheduled ? cron : null,
                    TriggerEventName = automationType == AutomationType.EventTriggered ? triggerEventName : null,
                    IsActive = GetBool(parameters, "isActive", true),
                    StepMode = ParseEnum(GetOptionalString(parameters, "stepMode"), StepExecutionMode.Sequential),
                    Steps = steps
                }
            }
        );

        return L["ChatPendingActionAutomationCreated", name, agent.Name];
    }

    private async Task<string> UpdateAutomationAsync(JsonElement parameters)
    {
        var automationId = GetRequiredGuid(parameters, "automationId");
        var automation = await _agentAutomationAppService.GetForEditAsync(automationId);

        if (parameters.TryGetProperty("name", out _))
        {
            automation.Name = GetRequiredString(parameters, "name");
        }

        if (parameters.TryGetProperty("description", out _))
        {
            automation.Description = GetOptionalString(parameters, "description");
        }

        if (parameters.TryGetProperty("isActive", out _))
        {
            automation.IsActive = GetBool(parameters, "isActive", automation.IsActive);
        }

        if (parameters.TryGetProperty("cron", out _))
        {
            automation.Cron = GetOptionalString(parameters, "cron");
        }

        if (parameters.TryGetProperty("triggerEventName", out _))
        {
            automation.TriggerEventName = GetOptionalString(parameters, "triggerEventName");
        }

        if (parameters.TryGetProperty("steps", out var stepsElement) && stepsElement.ValueKind == JsonValueKind.Array)
        {
            var steps = JsonSerializer.Deserialize<List<AutomationStepUpsertDto>>(stepsElement.GetRawText(), JsonOptions) ?? [];
            ValidateSteps(steps);
            var targetAgentId = automation.Steps.Select(x => x.TargetAgentId).FirstOrDefault(x => x.HasValue);

            if (targetAgentId.HasValue)
            {
                foreach (var step in steps.Where(
                             x => x.TargetAgentId == null && AutomationStepTargetRules.RequiresTargetAgent(x.ExecutionType, x.LoopEndOrder)
                         ))
                {
                    step.TargetAgentId = targetAgentId;
                }
            }

            automation.Steps = steps;
        }

        await _agentAutomationAppService.SaveAsync(new AutomationSaveDto { Automation = automation });

        return L["ChatPendingActionAutomationUpdated", automation.Name];
    }

    private async Task<string> DeleteAutomationAsync(JsonElement parameters)
    {
        var automationId = GetRequiredGuid(parameters, "automationId");
        var automation = await _agentAutomationAppService.GetForEditAsync(automationId);
        await _agentAutomationAppService.DeleteAsync(automationId);

        return L["ChatPendingActionAutomationDeleted", automation.Name];
    }

    private async Task<string> CreateAgentAsync(JsonElement parameters)
    {
        var name = GetRequiredString(parameters, "name");
        var providerId = GetOptionalString(parameters, "providerId") ?? AgentModelProviderIds.OpenAI;
        var model = GetOptionalString(parameters, "model");

        var plugins = new List<AgentPluginUpsertDto>();

        if (parameters.TryGetProperty("plugins", out var pluginsElement) && pluginsElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var pluginElement in pluginsElement.EnumerateArray())
            {
                var pluginName = GetRequiredString(pluginElement, "pluginName");
                var definition = _agentPluginManager.GetPluginDefinition(pluginName)
                    ?? throw new UserFriendlyException(L["ChatPendingActionUnknownPlugin", pluginName]);

                var configuration = new AgentPluginConfigurationDictionary();

                if (pluginElement.TryGetProperty("configuration", out var configurationElement) && configurationElement.ValueKind == JsonValueKind.Object)
                {
                    foreach (var property in configurationElement.EnumerateObject())
                    {
                        EnsureNotSecretName(property.Name);
                        configuration[property.Name] = ConvertJsonValue(property.Value);
                    }
                }

                plugins.Add(new AgentPluginUpsertDto
                {
                    PluginName = definition.Name,
                    IsEnabled = GetBool(pluginElement, "isEnabled", true),
                    Configuration = configuration
                });
            }
        }

        var automations = new List<AutomationUpsertDto>();

        if (parameters.TryGetProperty("automations", out var automationsElement) && automationsElement.ValueKind == JsonValueKind.Array)
        {
            automations = JsonSerializer.Deserialize<List<AutomationUpsertDto>>(automationsElement.GetRawText(), JsonOptions) ?? [];

            foreach (var automation in automations)
            {
                ValidateSteps(automation.Steps);
            }
        }

        var created = await _agentAppService.UpsertAsync(new AgentUpsertDto
        {
            Name = name,
            Description = GetOptionalString(parameters, "description"),
            ModelConfig = new AgentModelConfigUpsertDto
            {
                Type = providerId,
                Model = model,
                Endpoint = GetOptionalString(parameters, "endpoint"),
                ChatSystemPrompt = GetOptionalString(parameters, "chatSystemPrompt")
            },
            Plugins = plugins,
            McpServers = []
        });

        foreach (var automation in automations)
        {
            foreach (var step in automation.Steps.Where(
                         x => x.TargetAgentId == null && AutomationStepTargetRules.RequiresTargetAgent(x.ExecutionType, x.LoopEndOrder)
                     ))
            {
                step.TargetAgentId = created.Id;
            }

            await _agentAutomationAppService.SaveAsync(new AutomationSaveDto { Automation = automation });
        }

        return L["ChatPendingActionAgentCreated", created.Name];
    }

    private AgentUpsertDto MapAgentToUpsert(AgentDto agent) => new()
    {
        Id = agent.Id,
        ConcurrencyStamp = agent.ConcurrencyStamp,
        NodeId = agent.NodeId,
        UserId = agent.UserId,
        Status = agent.Status,
        Name = agent.Name,
        Version = agent.Version,
        Description = agent.Description,
        ResourceLimits = new AgentResourceLimitsDto
        {
            MemoryLimit = agent.ResourceLimits.MemoryLimit,
            CpuQuota = agent.ResourceLimits.CpuQuota,
            CpuShares = agent.ResourceLimits.CpuShares,
            BlkioWeight = agent.ResourceLimits.BlkioWeight
        },
        ModelConfig = MapModelConfig(agent.ModelConfig),
        McpServers = agent.McpServers.Select(mcpServer => new AgentMcpServerUpsertDto
        {
            Id = mcpServer.Id,
            ConcurrencyStamp = mcpServer.ConcurrencyStamp,
            Name = mcpServer.Name,
            Endpoint = mcpServer.Endpoint,
            TransportType = mcpServer.TransportType,
            Headers = mcpServer.Headers,
            IsActive = mcpServer.IsActive,
            ApprovalMode = mcpServer.ApprovalMode
        }).ToList(),
        Plugins = agent.Plugins.Select(plugin => new AgentPluginUpsertDto
        {
            Id = plugin.Id,
            ConcurrencyStamp = plugin.ConcurrencyStamp,
            PluginName = plugin.PluginName,
            IsEnabled = plugin.IsEnabled,
            Configuration = CleanEncryptedConfiguration(plugin.PluginName, plugin.Configuration)
        }).ToList(),
        ToolPolicies = agent.ToolPolicies
    };

    private AgentPluginConfigurationDictionary CleanEncryptedConfiguration(string pluginName, AgentPluginConfigurationDictionary? configuration)
    {
        var result = new AgentPluginConfigurationDictionary();

        if (configuration == null)
        {
            return result;
        }

        foreach (var (key, value) in configuration)
        {
            result[key] = value;
        }

        var definition = _agentPluginManager.GetPluginDefinition(pluginName);

        if (definition != null)
        {
            result.CleanEncrypted(definition.FieldDefinitions);
        }

        return result;
    }

    private static AgentModelConfigUpsertDto MapModelConfig(AgentModelConfigDto modelConfig) => new()
    {
        Id = modelConfig.Id == Guid.Empty ? null : modelConfig.Id,
        ConcurrencyStamp = modelConfig.ConcurrencyStamp,
        Type = modelConfig.Type,
        Model = modelConfig.Model,
        MaxInputTokens = modelConfig.MaxInputTokens,
        MaxOutputTokens = modelConfig.MaxOutputTokens,
        ChatSystemPrompt = modelConfig.ChatSystemPrompt,
        Temperature = modelConfig.Temperature,
        TopP = modelConfig.TopP,
        FrequencyPenalty = modelConfig.FrequencyPenalty,
        PresencePenalty = modelConfig.PresencePenalty,
        Endpoint = modelConfig.Endpoint,
        ImageType = modelConfig.ImageType,
        ImageModel = modelConfig.ImageModel,
        ImageEndpoint = modelConfig.ImageEndpoint,
        VideoType = modelConfig.VideoType,
        VideoModel = modelConfig.VideoModel,
        VideoEndpoint = modelConfig.VideoEndpoint,
        AudioType = modelConfig.AudioType,
        AudioModel = modelConfig.AudioModel,
        AudioEndpoint = modelConfig.AudioEndpoint,
        EmbeddingType = modelConfig.EmbeddingType,
        EmbeddingModel = modelConfig.EmbeddingModel,
        EmbeddingEndpoint = modelConfig.EmbeddingEndpoint,
        EmbeddingDimension = modelConfig.EmbeddingDimension
    };

    private static AutomationStepUpsertDto MapStepToUpsert(AutomationStepDto step) => new()
    {
        Order = step.Order,
        TargetAgentId = step.TargetAgentId,
        Name = step.Name,
        Description = step.Description,
        Action = step.Action,
        Parameters = step.Parameters.Select(parameter => new AutomationStepParameterDto(parameter.Name, parameter.Value ?? string.Empty)
        {
            IsTemplate = parameter.IsTemplate
        }).ToList(),
        Dependencies = step.Dependencies,
        ExecutionType = step.ExecutionType,
        ForEachItems = step.ForEachItems,
        MaxConcurrency = step.MaxConcurrency,
        Condition = step.Condition,
        IsConditionAIAssisted = step.IsConditionAIAssisted,
        TimeoutSeconds = step.TimeoutSeconds,
        ErrorPolicy = step.ErrorPolicy,
        CompensateStepOrder = step.CompensateStepOrder,
        LoopEndOrder = step.LoopEndOrder,
        MaxIterations = step.MaxIterations,
        UntilCondition = step.UntilCondition,
        WaitSeconds = step.WaitSeconds,
        WaitUntilCondition = step.WaitUntilCondition,
        WaitTimeoutSeconds = step.WaitTimeoutSeconds,
        GoalCondition = step.GoalCondition,
        MaxGoalRounds = step.MaxGoalRounds
    };

    private void ValidateSteps(List<AutomationStepUpsertDto> steps)
    {
        if (steps.Count > MaxSteps)
        {
            throw new UserFriendlyException(L["ChatPendingActionTooManySteps", MaxSteps]);
        }

        foreach (var step in steps)
        {
            foreach (var parameter in step.Parameters)
            {
                EnsureNotSecretName(parameter.Name);
            }
        }
    }

    private void EnsureNotSecretName(string? name)
    {
        if (name == null)
        {
            return;
        }

        var lowered = name.ToLowerInvariant();

        if (lowered.Contains("apikey") || lowered.Contains("secret") || lowered.Contains("password") || lowered.Contains("token") || lowered.Contains("credential"))
        {
            throw new UserFriendlyException(L["ChatPendingActionSecretNotAllowed"]);
        }
    }

    private async Task<string> GetAgentNameAsync(Guid agentId)
    {
        var agent = await _agentRepository.FirstOrDefaultAsync(x => x.Id == agentId);

        return agent?.Name ?? agentId.ToString();
    }

    private async Task<ChatPendingAction> GetOwnedActionAsync(Guid userId, Guid actionId) =>
        await _pendingActionRepository.GetAsync(x => x.Id == actionId && x.OwnerUserId == userId);

    private async Task<bool> ExpireIfNeededAsync(ChatPendingAction entity)
    {
        if (entity.Status == ChatPendingActionStatus.Pending && entity.ExpiresAtUtc <= DateTime.UtcNow)
        {
            entity.Status = ChatPendingActionStatus.Expired;
            await _pendingActionRepository.UpdateAsync(entity, autoSave: true);

            return true;
        }

        return false;
    }

    private async Task<ChatPendingActionDto> MapToDtoAsync(ChatPendingAction entity)
    {
        var agent = await _agentRepository.FirstOrDefaultAsync(x => x.Id == entity.RequestedByAgentId);

        return MapToDto(entity, agent?.Name);
    }

    private async Task<Dictionary<Guid, string>> GetAgentNamesAsync(IEnumerable<Guid> agentIds)
    {
        var ids = agentIds.Distinct().ToList();

        if (ids.Count == 0)
        {
            return new();
        }

        var agents = await _agentRepository.GetListAsync(x => ids.Contains(x.Id));

        return agents.ToDictionary(x => x.Id, x => x.Name);
    }

    private static ChatPendingActionDto MapToDto(ChatPendingAction entity, string? agentName)
    {
        return new ChatPendingActionDto
        {
            Id = entity.Id,
            ChatSessionId = entity.ChatSessionId,
            RequestedByAgentId = entity.RequestedByAgentId,
            RequestedByAgentName = agentName,
            OwnerUserId = entity.OwnerUserId,
            ActionType = entity.ActionType,
            Title = entity.Title,
            ParametersJson = entity.ParametersJson,
            Status = entity.Status,
            ResultMessage = entity.ResultMessage,
            ErrorMessage = entity.ErrorMessage,
            ExpiresAtUtc = entity.ExpiresAtUtc,
            ExecutedAtUtc = entity.ExecutedAtUtc,
            CreationTime = entity.CreationTime,
            CreatorId = entity.CreatorId,
            LastModificationTime = entity.LastModificationTime,
            LastModifierId = entity.LastModifierId,
            IsDeleted = entity.IsDeleted,
            DeleterId = entity.DeleterId,
            DeletionTime = entity.DeletionTime
        };
    }

    private static JsonElement ParseParametersObject(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return JsonDocument.Parse("{}").RootElement.Clone();
        }

        using var document = JsonDocument.Parse(json);

        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            throw new UserFriendlyException("ParametersJson must be a JSON object.");
        }

        return document.RootElement.Clone();
    }

    private static Guid GetRequiredGuid(JsonElement parameters, string name)
    {
        var value = GetOptionalString(parameters, name);

        return Guid.TryParse(value, out var id) ? id : throw new UserFriendlyException($"Parameter '{name}' must be a valid GUID.");
    }

    private static string GetRequiredString(JsonElement parameters, string name) =>
        GetOptionalString(parameters, name) ?? throw new UserFriendlyException($"Parameter '{name}' is required.");

    private static string? GetOptionalString(JsonElement parameters, string name) =>
        parameters.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static bool GetBool(JsonElement parameters, string name, bool defaultValue) =>
        parameters.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? value.GetBoolean()
            : defaultValue;

    private static TEnum ParseEnum<TEnum>(string? value, TEnum defaultValue) where TEnum : struct, Enum =>
        Enum.TryParse<TEnum>(value, true, out var parsed) ? parsed : defaultValue;

    private static object? ConvertJsonValue(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Number => value.TryGetInt64(out var longValue) ? longValue : value.GetDouble(),
        JsonValueKind.Array => value.EnumerateArray().Select(ConvertJsonValue).ToList(),
        JsonValueKind.Object => value.EnumerateObject().ToDictionary(x => x.Name, x => ConvertJsonValue(x.Value)),
        _ => null
    };
}