using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using OmniAgent.Agents.Plugins;
using OmniAgent.BlobStoring;
using OmniAgent.Clock;
using OmniAgent.Data;
using OmniAgent.Extensions;
using OmniAgent.Permissions;
using OmniAgent.Nodes;
using OmniAgent.Settings;
using Volo.Abp;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Users;

namespace OmniAgent.Agents;

public class LibraryAutomationPublicAppService : OmniAgentAppService, ILibraryAutomationPublicAppService
{
    private readonly IRepository<LibraryAutomation, Guid> _templateRepository;
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly IRepository<Node, Guid> _nodeRepository;
    private readonly IFileUrlProvider _fileUrlProvider;
    private readonly IAgentAppService _agentAppService;
    private readonly IAutomationAppService _automationAppService;
    private readonly AgentPluginManager _agentPluginManager;
    private readonly AgentHostAccessChecker _agentHostAccessChecker;

    public LibraryAutomationPublicAppService(
        IRepository<LibraryAutomation, Guid> templateRepository,
        IRepository<Agent, Guid> agentRepository,
        IRepository<Node, Guid> serverRepository,
        IFileUrlProvider fileUrlProvider,
        IAgentAppService agentAppService,
        IAutomationAppService automationAppService,
        AgentPluginManager agentPluginManager,
        AgentHostAccessChecker agentHostAccessChecker)
    {
        _templateRepository = templateRepository;
        _agentRepository = agentRepository;
        _nodeRepository = serverRepository;
        _fileUrlProvider = fileUrlProvider;
        _agentAppService = agentAppService;
        _automationAppService = automationAppService;
        _agentPluginManager = agentPluginManager;
        _agentHostAccessChecker = agentHostAccessChecker;
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<PagedListDto<LibraryAutomationPublicListDto>> GetPublicListAsync(LibraryAutomationListRequestDto input)
    {
        var search = input.Search?.Trim().ToLowerInvariant();

        input.OrderBy = input.SortBy switch
        {
            LibraryAutomationSortBy.Newest => "CreationTime desc",
            LibraryAutomationSortBy.Popular => "UsageCount desc",
            _ => "IsFeatured desc, IsVerified desc, DisplayOrder asc"
        };

        var result = await _templateRepository.ToPagedListAsync<LibraryAutomation, LibraryAutomationPublicListDto>(
            input,
            AppObjectMapper,
            query: q => q.Where(x => x.Status == LibraryAutomationStatus.Published || x.PendingChange != null)
                .If(input.CategoryId.HasValue, iq => iq.Where(x => x.CategoryId == input.CategoryId!.Value))
                .If(input.IsVerified, iq => iq.Where(x => x.IsVerified == input.IsVerified))
                .If(input.IsOfficial, iq => iq.Where(x => !x.UserId.HasValue))
                .If(input.IsFeatured, iq => iq.Where(x => x.IsFeatured == input.IsFeatured))
                .If(!string.IsNullOrEmpty(search), iq => iq.Where(x => x.Name.ToLower().Contains(search!) || (x.Description != null && x.Description.ToLower().Contains(search!))))
        );

        foreach (var dto in result.Items)
        {
            dto.ThumbnailPath = _fileUrlProvider.GetFileUrl(dto.ThumbnailPath);
        }

        return result;
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<LibraryAutomationPublicDto> GetPublicAsync(Guid id)
    {
        var userId = CurrentUser.GetId();
        var hasPermission = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.LibraryAutomations.Default);

        var template = await _templateRepository.GetAsync(
            x => x.Id == id
                 && (hasPermission
                     || x.UserId == userId
                     || x.Status == LibraryAutomationStatus.Published),
            q => q.Include(x => x.User).Include(x => x.Category)
        );

        var dto = ObjectMapper.Map<LibraryAutomation, LibraryAutomationPublicDto>(template);

        return dto;
    }

    [Authorize]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemotePublicServiceName)]
    public async Task<LibraryAutomationCloneResultDto> CloneToAgentAsync(LibraryAutomationCloneDto input)
    {
        var userId = CurrentUser.GetId();
        var hasPermission = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.LibraryAutomations.Default);

        var template = await AsyncExecuter.FirstOrDefaultAsync(
                           (await _templateRepository.GetQueryableAsync())
                           .AsNoTracking()
                           .Where(
                               x => x.Id == input.LibraryAutomationId
                                    && (hasPermission
                                        || x.UserId == userId
                                        || x.Status == LibraryAutomationStatus.Published)
                           )
                       )
                       ?? throw new EntityNotFoundException(typeof(LibraryAutomation), input.LibraryAutomationId);

        if (!await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.AgentHostAccess))
        {
            _agentHostAccessChecker.EnsureTemplateAllowed(template);
        }

        var availableNode = await AsyncExecuter.FirstOrDefaultAsync(
            (await _nodeRepository.GetQueryableAsync())
            .Where(
                x => !x.IsDisabled
                     && x.OfflineSinceUtc == null
                     && x.MaxAgents > x.Agents.Count(a => a.Status != AgentStatus.Suspended)
            )
            .OrderBy(x => x.IsEnrolled)
            .ThenBy(x => x.Agents.Count(a => a.Status != AgentStatus.Suspended))
            .AsNoTracking()
        ) ?? throw new UserFriendlyException(L["NoAvailableNode"]);

        var agent = new Agent
        {
            NodeId = availableNode.Id,
            UserId = userId,
            Name = input.AgentName ?? template.Name,
            Description = template.AgentBio,
            Status = AgentStatus.Draft,
            Version = await SettingProvider.GetOrNullAsync(OmniAgentSettings.Agent.LatestVersion) ?? "latest"
        };

        ObjectMapper.Map(template.ModelConfig, agent.ModelConfig);
        ObjectMapper.Map(template.McpServers, agent.McpServers);

        ObjectMapper.Map(template.Plugins, agent.Plugins);

        await _agentRepository.InsertAsync(agent);

        await CurrentUnitOfWork!.SaveChangesAsync();

        foreach (var entry in template.Automations)
        {
            var automationUpsert = ToAutomationUpsertDto(
                ObjectMapper.Map<Automation, AutomationDto>(ObjectMapper.Map<LibraryAutomationEntry, Automation>(entry))
            );

            foreach (var step in automationUpsert.Steps.Where(
                         x => x.TargetAgentId == null && AutomationStepTargetRules.RequiresTargetAgent(x.ExecutionType, x.LoopEndOrder)
                     ))
            {
                step.TargetAgentId = agent.Id;
            }

            await _automationAppService.SaveAsync(new AutomationSaveDto { Automation = automationUpsert });
        }

        await (await _templateRepository.GetQueryableAsync())
            .Where(t => t.Id == template.Id)
            .ExecuteUpdateAsync(b => b.SetProperty(a => a.UsageCount, a => a.UsageCount + 1));

        return new LibraryAutomationCloneResultDto
        {
            AgentId = agent.Id
        };
    }

    [Authorize(OmniAgentPermissions.Agents.Default)]
    public async Task<AutomationRecipeDto> ExportAsync(Guid agentId)
    {
        var agent = await _agentAppService.GetAsync(agentId);

        // Skills are private, so they are only exported by their owner.
        var skills = agent.UserId == CurrentUser.Id ? await GetExportedSkillsAsync(agentId) : [];

        StripModelConfigSecrets(agent.ModelConfig);

        var automations = await _automationAppService.GetForAgentAsync(agentId);

        foreach (var automation in automations)
        {
            automation.ApiKey = null;
        }

        foreach (var mcpServer in agent.McpServers)
        {
            McpServerSecrets.Strip(mcpServer);
        }

        foreach (var plugin in agent.Plugins)
        {
            var definition = _agentPluginManager.GetPluginDefinition(plugin.PluginName);
            if (definition != null)
            {
                plugin.Configuration = _agentPluginManager.MapConfiguration(
                    plugin.Configuration,
                    new AgentPluginConfigurationDictionary(),
                    definition.FieldDefinitions
                );
            }
        }

        return new AutomationRecipeDto
        {
            ExportedAt = Clock.Now,
            Agent = new AgentRecipeDto
            {
                Name = agent.Name,
                Description = agent.Description,
                Version = agent.Version,
                ResourceLimits = agent.ResourceLimits,
                ModelConfig = agent.ModelConfig,
                McpServers = agent.McpServers,
                Plugins = agent.Plugins,
                Automations = automations,
                Skills = skills
            }
        };
    }

    [Authorize(OmniAgentPermissions.Agents.Default)]
    public async Task<AutomationRecipeDto> ExportLibraryItemAsync(Guid libraryAutomationId)
    {
        var item = await _templateRepository.GetAsync(libraryAutomationId);

        if (item.Status != LibraryAutomationStatus.Published
            && item.UserId != CurrentUser.Id
            && !await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.LibraryAutomations.Upsert))
        {
            throw new UserFriendlyException(L["LibraryAutomationNotFound"]);
        }

        var agent = new AgentRecipeDto
        {
            Name = item.Name,
            Description = item.Description,
            Version = "latest",
            ModelConfig = ObjectMapper.Map<AgentModelConfig, AgentModelConfigDto>(
                ObjectMapper.Map<LibraryAutomationModelConfig, AgentModelConfig>(item.ModelConfig)
            ),
            McpServers = item.McpServers.Select(x => ObjectMapper.Map<AgentMcpServer, AgentMcpServerDto>(ObjectMapper.Map<LibraryAutomationMcpServer, AgentMcpServer>(x))).ToList(),
            Plugins = item.Plugins.Select(x => ObjectMapper.Map<AgentPlugin, AgentPluginDto>(ObjectMapper.Map<LibraryAutomationPlugin, AgentPlugin>(x))).ToList(),
            Automations = item.Automations.Select(x => ObjectMapper.Map<Automation, AutomationDto>(ObjectMapper.Map<LibraryAutomationEntry, Automation>(x))).ToList()
        };

        foreach (var plugin in agent.Plugins)
        {
            var definition = _agentPluginManager.GetPluginDefinition(plugin.PluginName);
            if (definition != null)
            {
                plugin.Configuration = _agentPluginManager.MapConfiguration(
                    plugin.Configuration,
                    new AgentPluginConfigurationDictionary(),
                    definition.FieldDefinitions
                );
            }
        }

        return new AutomationRecipeDto
        {
            ExportedAt = Clock.Now,
            Agent = agent
        };
    }

    [Authorize(OmniAgentPermissions.Agents.Default)]
    public async Task<Guid> ImportAsync(AutomationRecipeDto recipe)
    {
        if (recipe == null ||
            !string.Equals(recipe.Format, AutomationRecipeDto.RecipeFormat, StringComparison.OrdinalIgnoreCase) ||
            recipe.Version > AutomationRecipeDto.SupportedVersion ||
            recipe.Agent == null ||
            string.IsNullOrWhiteSpace(recipe.Agent.Name))
        {
            throw new UserFriendlyException(L["Recipe:InvalidRecipe"]);
        }

        var upsertDto = new AgentUpsertDto
        {
            Name = recipe.Agent.Name,
            Description = recipe.Agent.Description,
            Version = string.IsNullOrWhiteSpace(recipe.Agent.Version) ? "latest" : recipe.Agent.Version,
            ResourceLimits = recipe.Agent.ResourceLimits,
            ModelConfig = ToModelConfigUpsertDto(recipe.Agent.ModelConfig),
            McpServers = recipe.Agent.McpServers.Select(ToMcpServerUpsertDto).ToList(),
            Plugins = recipe.Agent.Plugins.Select(ToPluginUpsertDto).ToList()
        };

        upsertDto.SkillIds = await ImportSkillsAsync(recipe.Agent.Skills);

        var created = await _agentAppService.UpsertAsync(upsertDto);

        foreach (var automation in recipe.Agent.Automations)
        {
            var automationUpsert = ToAutomationUpsertDto(automation);

            foreach (var step in automationUpsert.Steps.Where(
                         x => x.TargetAgentId == null && AutomationStepTargetRules.RequiresTargetAgent(x.ExecutionType, x.LoopEndOrder)
                     ))
            {
                step.TargetAgentId = created.Id;
            }

            await _automationAppService.SaveAsync(new AutomationSaveDto { Automation = automationUpsert });
        }

        return created.Id;
    }

    private async Task<List<AgentSkillRecipeDto>> GetExportedSkillsAsync(Guid agentId)
    {
        var skillService = LazyServiceProvider.LazyGetRequiredService<IAgentSkillAppService>();
        var skillIds = (await skillService.GetAgentSkillsAsync(agentId)).Select(x => x.SkillId).ToList();
        var result = new List<AgentSkillRecipeDto>(skillIds.Count);

        foreach (var skill in await skillService.GetManyAsync(skillIds))
        {
            result.Add(
                new AgentSkillRecipeDto
                {
                    Name = skill.Name,
                    Description = skill.Description,
                    Instructions = skill.Instructions,
                    ExtraFrontmatter = skill.ExtraFrontmatter,
                    Files = skill.Files
                }
            );
        }

        return result;
    }

    // Recipe text is untrusted: the count is checked here and each skill is validated by the skill service.
    private async Task<List<Guid>?> ImportSkillsAsync(List<AgentSkillRecipeDto>? skills)
    {
        if (skills is not { Count: > 0 })
        {
            return null;
        }

        if (skills.Count > AgentSkillLimits.MaxSkillsPerAgent
            || skills.Any(x => string.IsNullOrWhiteSpace(x?.Name) || string.IsNullOrWhiteSpace(x.Instructions)))
        {
            throw new UserFriendlyException(L["Recipe:InvalidRecipe"]);
        }

        var skillService = LazyServiceProvider.LazyGetRequiredService<IAgentSkillAppService>();
        var existing = await skillService.GetListAsync();
        var skillIds = new List<Guid>();

        foreach (var skill in skills)
        {
            var baseName = skill.Name.Trim();
            var name = baseName;
            var match = existing.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));

            // An existing skill is never overwritten: a different text under the same name gets a suffix.
            for (var i = 2; match != null && !await IsSameSkillAsync(skillService, match, skill); i++)
            {
                var suffix = $" ({i})";
                name = $"{baseName[..Math.Min(baseName.Length, AgentSkillLimits.MaxNameLength - suffix.Length)]}{suffix}";
                match = existing.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
            }

            if (match == null)
            {
                match = await skillService.UpsertAsync(
                    new AgentSkillUpsertDto
                    {
                        Name = name,
                        Description = skill.Description,
                        Instructions = skill.Instructions,
                        ExtraFrontmatter = skill.ExtraFrontmatter,
                        Files = skill.Files
                    }
                );
                existing.Add(match);
            }

            skillIds.Add(match.Id);
        }

        return skillIds;
    }

    private static async Task<bool> IsSameSkillAsync(IAgentSkillAppService skillService, AgentSkillDto existing, AgentSkillRecipeDto recipe)
    {
        if (existing.Instructions != recipe.Instructions
            || existing.Description != recipe.Description?.Trim()
            || existing.ExtraFrontmatter != recipe.ExtraFrontmatter)
        {
            return false;
        }

        var files = (await skillService.GetAsync(existing.Id)).Files;

        return files.Select(x => (x.Path, x.Content))
            .ToHashSet()
            .SetEquals((recipe.Files ?? []).Select(x => (x.Path, x.Content)));
    }

    private static void StripModelConfigSecrets(AgentModelConfigDto modelConfig)
    {
        modelConfig.ApiKey = null;
        modelConfig.ApiSecret = null;
        modelConfig.ImageApiKey = null;
        modelConfig.ImageApiSecret = null;
        modelConfig.VideoApiKey = null;
        modelConfig.VideoApiSecret = null;
        modelConfig.AudioApiKey = null;
        modelConfig.AudioApiSecret = null;
        modelConfig.EmbeddingApiKey = null;
        modelConfig.EmbeddingApiSecret = null;
    }

    private static AgentModelConfigUpsertDto ToModelConfigUpsertDto(AgentModelConfigDto modelConfig)
    {
        return new AgentModelConfigUpsertDto
        {
            Type = modelConfig.Type,
            Model = modelConfig.Model,
            MaxInputTokens = modelConfig.MaxInputTokens,
            MaxOutputTokens = modelConfig.MaxOutputTokens,
            ChatSystemPrompt = modelConfig.ChatSystemPrompt,
            Temperature = modelConfig.Temperature,
            TopP = modelConfig.TopP,
            FrequencyPenalty = modelConfig.FrequencyPenalty,
            PresencePenalty = modelConfig.PresencePenalty,
            ApiKey = null,
            ApiSecret = null,
            Endpoint = modelConfig.Endpoint,
            ImageType = modelConfig.ImageType,
            ImageModel = modelConfig.ImageModel,
            ImageApiKey = null,
            ImageApiSecret = null,
            ImageEndpoint = modelConfig.ImageEndpoint,
            VideoType = modelConfig.VideoType,
            VideoModel = modelConfig.VideoModel,
            VideoApiKey = null,
            VideoApiSecret = null,
            VideoEndpoint = modelConfig.VideoEndpoint,
            AudioType = modelConfig.AudioType,
            AudioModel = modelConfig.AudioModel,
            AudioApiKey = null,
            AudioApiSecret = null,
            AudioEndpoint = modelConfig.AudioEndpoint,
            EmbeddingType = modelConfig.EmbeddingType,
            EmbeddingModel = modelConfig.EmbeddingModel,
            EmbeddingApiKey = null,
            EmbeddingApiSecret = null,
            EmbeddingEndpoint = modelConfig.EmbeddingEndpoint,
            EmbeddingDimension = modelConfig.EmbeddingDimension
        };
    }

    private static AgentMcpServerUpsertDto ToMcpServerUpsertDto(AgentMcpServerDto mcpServer)
    {
        return new AgentMcpServerUpsertDto
        {
            Name = mcpServer.Name,
            Endpoint = mcpServer.Endpoint,
            TransportType = mcpServer.TransportType,
            Headers = mcpServer.Headers,
            IsActive = mcpServer.IsActive,
            ApprovalMode = mcpServer.ApprovalMode < McpToolApprovalMode.Destructive ? McpToolApprovalMode.Destructive : mcpServer.ApprovalMode
        };
    }

    private static AgentPluginUpsertDto ToPluginUpsertDto(AgentPluginDto plugin)
    {
        return new AgentPluginUpsertDto
        {
            PluginName = plugin.PluginName,
            IsEnabled = plugin.IsEnabled,
            Configuration = plugin.Configuration
        };
    }

    private static AutomationUpsertDto ToAutomationUpsertDto(AutomationDto automation)
    {
        return new AutomationUpsertDto
        {
            Name = automation.Name,
            Description = automation.Description,
            Type = automation.Type,
            Priority = automation.Priority,
            Cron = automation.Cron,
            Interval = automation.Interval,
            // Recipe files are untrusted JSON; a date without an offset is taken as UTC.
            StartDate = automation.StartDate.HasValue ? ZonedTime.ToUtc(automation.StartDate.Value, null) : null,
            EndDate = automation.EndDate.HasValue ? ZonedTime.ToUtc(automation.EndDate.Value, null) : null,
            Steps = automation.Steps.Select(ToStepUpsertDto).ToList(),
            StepMode = automation.StepMode,
            ContinueOnStepFailure = automation.ContinueOnStepFailure,
            MaxRetries = automation.MaxRetries,
            Timeout = automation.Timeout,
            IsActive = automation.IsActive,
            DryRun = automation.DryRun,
            TriggerEventName = automation.TriggerEventName,
            ApiKey = null
        };
    }

    private static AutomationStepUpsertDto ToStepUpsertDto(AutomationStepDto step)
    {
        return new AutomationStepUpsertDto
        {
            Order = step.Order,
            Name = step.Name,
            Description = step.Description,
            Action = step.Action,
            Parameters = step.Parameters,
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
    }
}