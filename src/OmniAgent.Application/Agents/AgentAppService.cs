using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using OmniAgent.Agents.Approvals;
using OmniAgent.Agents.Jobs;
using OmniAgent.Agents.Plugins;
using OmniAgent.Agents.Providers;
using OmniAgent.Agents.ToolPolicies;
using OmniAgent.BackgroundJobs;
using OmniAgent.Data;
using OmniAgent.Extensions;
using OmniAgent.Nodes;
using OmniAgent.Permissions;
using OmniAgent.Settings;
using OmniAgent.Sharing;
using Volo.Abp;
using Volo.Abp.Auditing;
using Volo.Abp.Caching;
using Volo.Abp.Data;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Security.Encryption;
using Volo.Abp.SettingManagement;
using Volo.Abp.Settings;
using Volo.Abp.Timing;
using Volo.Abp.Users;

namespace OmniAgent.Agents;

public class AgentAppService : OmniAgentAppService, IAgentAppService
{
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly IRepository<Node, Guid> _nodeRepository;
    private readonly IStringEncryptionService _stringEncryptionService;
    private readonly IHangfireJobManager _hangfireJobManager;
    private readonly AgentUpgradeManager _agentUpgradeManager;
    private readonly AgentPluginManager _agentPluginManager;
    private readonly IDistributedCache<string> _authCache;
    private readonly AgentModelProviderValidator _agentModelProviderValidator;
    private readonly LocalAgentLauncher _localAgentLauncher;
    private readonly INodeContainerRemover _containerRemover;
    private readonly INodeContainerLogReader _containerLogReader;
    private readonly AgentHostAccessChecker _agentHostAccessChecker;
    private readonly AgentAccessPolicy _agentAccessPolicy;
    private readonly IRepository<AgentSkill, Guid> _agentSkillRepository;
    private readonly IRepository<AgentSkillAttachment, Guid> _agentSkillAttachmentRepository;
    private readonly IRepository<ResourceShare, Guid> _resourceShareRepository;
    private readonly IRepository<Automation, Guid> _automationRepository;

    private static readonly HashSet<string> RestrictedSharedProperties =
    [
        nameof(AgentListDto.UserEmail),
        nameof(AgentListDto.ServerName),
        nameof(AgentListDto.ModelConfigType),
        nameof(AgentListDto.ModelConfigModel),
        nameof(AgentListDto.PluginsCount),
        nameof(AgentListDto.McpServersCount),
        nameof(AgentListDto.AutomationsCount)
    ];

    public AgentAppService(
        IRepository<Agent, Guid> agentRepository,
        IRepository<Node, Guid> nodeRepository,
        IStringEncryptionService stringEncryptionService,
        IHangfireJobManager hangfireJobManager,
        AgentUpgradeManager agentUpgradeManager,
        AgentPluginManager agentPluginManager,
        IDistributedCache<string> authCache,
        AgentModelProviderValidator agentModelProviderValidator,
        LocalAgentLauncher localAgentLauncher,
        INodeContainerRemover containerRemover,
        INodeContainerLogReader containerLogReader,
        AgentHostAccessChecker agentHostAccessChecker,
        AgentAccessPolicy agentAccessPolicy,
        IRepository<AgentSkill, Guid> agentSkillRepository,
        IRepository<AgentSkillAttachment, Guid> agentSkillAttachmentRepository,
        IRepository<ResourceShare, Guid> resourceShareRepository,
        IRepository<Automation, Guid> automationRepository)
    {
        _automationRepository = automationRepository;
        _resourceShareRepository = resourceShareRepository;
        _agentSkillRepository = agentSkillRepository;
        _agentSkillAttachmentRepository = agentSkillAttachmentRepository;
        _agentAccessPolicy = agentAccessPolicy;
        _agentRepository = agentRepository;
        _nodeRepository = nodeRepository;
        _stringEncryptionService = stringEncryptionService;
        _hangfireJobManager = hangfireJobManager;
        _agentUpgradeManager = agentUpgradeManager;
        _agentPluginManager = agentPluginManager;
        _authCache = authCache;
        _agentModelProviderValidator = agentModelProviderValidator;
        _localAgentLauncher = localAgentLauncher;
        _containerRemover = containerRemover;
        _containerLogReader = containerLogReader;
        _agentHostAccessChecker = agentHostAccessChecker;
    }

    [Authorize]
    public async Task<AgentGridPagedResultDto> GetGridPagedListAsync(AgentGridPagedResultRequestDto input)
    {
        var userId = CurrentUser.GetId();
        var search = input.Search?.Trim().ToLowerInvariant();
        var access = await _agentAccessPolicy.GetScopeAsync(userId, ResourceCapability.View);
        var includeAllUsers = access.CanAccessAll;

        var sharedAgentIds = includeAllUsers || UsesRestrictedSharedProperty(input)
            ? []
            : access.SharedAgentIds;

        var query = (await _agentRepository.GetQueryableAsync())
            .Where(x => includeAllUsers || x.UserId == userId || sharedAgentIds.Contains(x.Id))
            .WhereIf(includeAllUsers && input.UserId.HasValue, x => x.UserId == input.UserId)
            .WhereIf(input.CreationTimeFrom.HasValue, x => x.CreationTime >= input.CreationTimeFrom!.Value)
            .WhereIf(input.CreationTimeTo.HasValue, x => x.CreationTime < input.CreationTimeTo!.Value)
            .WhereIf(
                !string.IsNullOrEmpty(search),
                x => x.Name.ToLower().Contains(search!)
                     || (includeAllUsers
                         && (x.User.UserName.ToLower().Contains(search!)
                             || x.User.Email.ToLower().Contains(search!)
                             || x.Node.Name.ToLower().Contains(search!)))
            );

        var statusCounts = await AsyncExecuter.ToListAsync(
            query.GroupBy(x => x.Status).Select(g => new { Status = g.Key, Count = g.Count() })
        );

        var page = await query
            .WhereIf(input.Status.HasValue, x => x.Status == input.Status)
            .ToPagedResultAsync<AgentListDto>(input, AsyncExecuter, AppObjectMapper);

        await FillActiveCountsAsync(page.Data);

        if (sharedAgentIds.Count > 0)
        {
            await RedactSharedAgentsAsync(page.Data, sharedAgentIds, userId);
        }

        return new AgentGridPagedResultDto
        {
            Data = page.Data,
            Total = page.Total,
            StatusCounts = statusCounts.ToDictionary(x => x.Status, x => x.Count)
        };
    }

    [Authorize(OmniAgentPermissions.Agents.Default)]
    public async Task<GridPagedResultDto<NameValueDto<Guid>>> GetUserSelectListAsync(GridPagedResultRequestDto input)
    {
        var users = (await _agentRepository.GetQueryableAsync()).Select(x => x.User).Distinct();

        return await users.ToPagedResultAsync<NameValueDto<Guid>>(
            input,
            AsyncExecuter,
            AppObjectMapper,
            q => q.OrderBy(x => x.Name).ThenBy(x => x.Value)
        );
    }

    private static bool UsesRestrictedSharedProperty(GridPagedResultRequestDto input) =>
        (input.Filters?.Any(x => IsRestrictedSharedProperty(x.Property)) ?? false)
        || (input.Sorts?.Any(x => IsRestrictedSharedProperty(x.Property)) ?? false);

    private static bool IsRestrictedSharedProperty(string property) =>
        RestrictedSharedProperties.Contains(property.Split('.')[0].Trim());

    private async Task RedactSharedAgentsAsync(List<AgentListDto> agents, List<Guid> sharedAgentIds, Guid userId)
    {
        var sharedIds = (await _agentRepository.GetListAsync(x => sharedAgentIds.Contains(x.Id) && x.UserId != userId))
            .Select(x => x.Id)
            .ToHashSet();

        foreach (var agent in agents.Where(x => sharedIds.Contains(x.Id)))
        {
            agent.IsShared = true;
            agent.UserEmail = null!;
            agent.ServerName = null!;
            agent.ModelConfigType = null;
            agent.ModelConfigModel = null;
            agent.PluginsCount = 0;
            agent.McpServersCount = 0;
            agent.AutomationsCount = 0;
        }
    }

    private async Task FillActiveCountsAsync(List<AgentListDto> agents)
    {
        if (agents.Count == 0)
        {
            return;
        }

        var agentIds = agents.Select(x => x.Id).ToList();
        var queryable = await _agentRepository.GetQueryableAsync();

        var counts = await _agentRepository.AsyncExecuter.ToListAsync(
            queryable
                .Where(x => agentIds.Contains(x.Id))
                .Select(
                    x => new
                    {
                        x.Id,
                        Plugins = x.Plugins.Count(p => p.IsEnabled),
                        McpServers = x.McpServers.Count(m => m.IsActive),
                    }
                )
        );

        foreach (var agent in agents)
        {
            var count = counts.FirstOrDefault(c => c.Id == agent.Id);
            if (count != null)
            {
                agent.PluginsCount = count.Plugins;
                agent.McpServersCount = count.McpServers;
            }
        }

        var agentIdSet = agentIds.ToHashSet();
        var automations = (await _automationRepository.GetListAsync())
            .Where(x => x.GetTargetAgentIds().Any(agentIdSet.Contains))
            .ToList();

        foreach (var agent in agents)
        {
            agent.AutomationsCount = automations.Count(x => x.GetTargetAgentIds().Contains(agent.Id));
        }
    }

    [Authorize(OmniAgentPermissions.Agents.Default)]
    public async Task<GridPagedResultDto<NameValueDto<Guid>>> GetSelectListAsync(GridPagedResultRequestDto input)
    {
        return await _agentRepository.ToPagedResultAsync<Agent, NameValueDto<Guid>>(input, AppObjectMapper);
    }

    [Authorize]
    public async Task<AgentDto> GetAsync(Guid id)
    {
        var canViewAll = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Default);
        var userId = CurrentUser.GetId();

        var entity = await _agentRepository.GetAsync(
            x => x.Id == id && (canViewAll || x.UserId == userId),
            q => q.Include(x => x.ModelConfig)
                .Include(x => x.McpServers)
                .Include(x => x.Plugins)
                .Include(x => x.Node)
        );

        return await MapToMaskedDtoAsync(entity);
    }

    [Authorize]
    public async Task<AgentDto> UpsertAsync(AgentUpsertDto input)
    {
        await _agentModelProviderValidator.ValidateAsync(
            input.ModelConfig.Type,
            input.ModelConfig.ImageType,
            input.ModelConfig.VideoType,
            input.ModelConfig.AudioType,
            input.ModelConfig.EmbeddingType
        );
        await _agentModelProviderValidator.ValidateExtraFieldsAsync(input.ModelConfig);

        var canManageAgents = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Upsert);
        var userId = CurrentUser.GetId();

        if (!canManageAgents && !CurrentUser.EmailVerified)
        {
            throw new UserFriendlyException(L["PleaseVerifyYourEmailForCreatingAgent"]);
        }

        var entity = input.Id.HasValue
            ? await _agentRepository.GetAsync(
                x => x.Id == input.Id && (canManageAgents || x.UserId == userId),
                q => q.Include(x => x.ModelConfig)
                    .Include(x => x.McpServers)
                    .Include(x => x.Plugins)
                    .Include(x => x.SkillAttachments)
            )
            : new Agent();

        entity.SetConcurrencyStampIfNotNull(input.ConcurrencyStamp);

        var oldStatus = entity.Status;
        var oldNodeId = entity.NodeId;
        var oldUserId = entity.UserId;
        var oldRequiredTags = entity.RequiredTags;
        var oldVersion = entity.Version;
        var oldMemoryLimit = entity.ResourceLimits.MemoryLimit;
        var oldCpuQuota = entity.ResourceLimits.CpuQuota;
        var oldCpuShares = entity.ResourceLimits.CpuShares;
        var oldBlkioWeight = entity.ResourceLimits.BlkioWeight;
        var oldToolPolicies = entity.ToolPolicies.ToList();
        var previouslyEnabledPlugins = entity.Plugins.Where(x => x.IsEnabled).Select(x => x.PluginName).ToHashSet();
        var disabledPlugins = new List<string>();

        var canUseHostAccess = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.AgentHostAccess);

        if (!canUseHostAccess)
        {
            _agentHostAccessChecker.EnsureMcpServersAllowed(input.McpServers, entity.McpServers);
        }
        else if (canManageAgents && _agentHostAccessChecker.IntroducesHostAccess(input, entity))
        {
            var ownerId = input.UserId != Guid.Empty
                ? input.UserId
                : input.Id.HasValue
                    ? entity.UserId
                    : userId;

            if (ownerId != userId && !await _agentHostAccessChecker.IsGrantedForUserAsync(ownerId))
            {
                throw new UserFriendlyException(L["AgentOwnerHostAccessRequired"]);
            }
        }

        ObjectMapper.Map(input, entity);

        MergeAgentCollections(input, entity);

        entity.RequiredTags = NodeTags.Normalize(input.RequiredTags);

        if (!NodeTags.AreValid(entity.RequiredTags))
        {
            throw new UserFriendlyException(L["NodeTagsInvalid"]);
        }

        if (!canManageAgents)
        {
            entity.RequiredTags = oldRequiredTags;
            entity.NodeId = oldNodeId;
            entity.UserId = oldUserId;
            entity.Version = oldVersion;
            entity.Status = oldStatus;

            entity.ResourceLimits.MemoryLimit = oldMemoryLimit;
            entity.ResourceLimits.CpuQuota = oldCpuQuota;
            entity.ResourceLimits.CpuShares = oldCpuShares;
            entity.ResourceLimits.BlkioWeight = oldBlkioWeight;
        }

        entity.ModelConfig.ApiKey = !input.ModelConfig.ApiKey.IsNullOrEmpty() ? _stringEncryptionService.Encrypt(input.ModelConfig.ApiKey) : entity.ModelConfig.ApiKey;
        entity.ModelConfig.ApiSecret = !input.ModelConfig.ApiSecret.IsNullOrEmpty() ? _stringEncryptionService.Encrypt(input.ModelConfig.ApiSecret) : entity.ModelConfig.ApiSecret;
        entity.ModelConfig.ImageApiKey = !input.ModelConfig.ImageApiKey.IsNullOrEmpty() ? _stringEncryptionService.Encrypt(input.ModelConfig.ImageApiKey) : entity.ModelConfig.ImageApiKey;
        entity.ModelConfig.ImageApiSecret = !input.ModelConfig.ImageApiSecret.IsNullOrEmpty() ? _stringEncryptionService.Encrypt(input.ModelConfig.ImageApiSecret) : entity.ModelConfig.ImageApiSecret;
        entity.ModelConfig.VideoApiKey = !input.ModelConfig.VideoApiKey.IsNullOrEmpty() ? _stringEncryptionService.Encrypt(input.ModelConfig.VideoApiKey) : entity.ModelConfig.VideoApiKey;
        entity.ModelConfig.VideoApiSecret = !input.ModelConfig.VideoApiSecret.IsNullOrEmpty() ? _stringEncryptionService.Encrypt(input.ModelConfig.VideoApiSecret) : entity.ModelConfig.VideoApiSecret;
        entity.ModelConfig.AudioApiKey = !input.ModelConfig.AudioApiKey.IsNullOrEmpty() ? _stringEncryptionService.Encrypt(input.ModelConfig.AudioApiKey) : entity.ModelConfig.AudioApiKey;
        entity.ModelConfig.AudioApiSecret = !input.ModelConfig.AudioApiSecret.IsNullOrEmpty() ? _stringEncryptionService.Encrypt(input.ModelConfig.AudioApiSecret) : entity.ModelConfig.AudioApiSecret;
        entity.ModelConfig.EmbeddingApiKey = !input.ModelConfig.EmbeddingApiKey.IsNullOrEmpty() ? _stringEncryptionService.Encrypt(input.ModelConfig.EmbeddingApiKey) : entity.ModelConfig.EmbeddingApiKey;
        entity.ModelConfig.EmbeddingApiSecret = !input.ModelConfig.EmbeddingApiSecret.IsNullOrEmpty() ? _stringEncryptionService.Encrypt(input.ModelConfig.EmbeddingApiSecret) : entity.ModelConfig.EmbeddingApiSecret;

        var canApprove = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Approve);

        PrepareToolPolicies(entity, oldToolPolicies, canApprove);

        foreach (var pluginInput in input.Plugins)
        {
            var pluginDefinition = _agentPluginManager.GetPluginDefinition(pluginInput.PluginName);
            if (pluginDefinition == null)
            {
                continue;
            }

            var pluginEntity = entity.Plugins.FirstOrDefault(p => p.PluginName == pluginInput.PluginName);

            if (!canUseHostAccess && _agentHostAccessChecker.ApplyRestrictedPlugin(pluginDefinition, pluginInput, pluginEntity))
            {
                continue;
            }

            if (!canApprove && await DisablesApprovalAsync(pluginDefinition, pluginInput, pluginEntity))
            {
                throw new UserFriendlyException(L["AgentDisableApprovalRequiresPermission"]);
            }

            if (pluginDefinition.Name == "Telegram"
                && await LazyServiceProvider.LazyGetRequiredService<TelegramApprovalChannel>()
                    .IsApprovalBotAsync(pluginInput.Configuration.GetValueOrDefaultAs<string>("BotToken")))
            {
                throw new UserFriendlyException(L["TelegramApprovalBotTokenInUse"]);
            }

            if (pluginEntity == null)
            {
                pluginEntity = new AgentPlugin(GuidGenerator.Create())
                {
                    AgentId = entity.Id,
                    PluginName = pluginInput.PluginName
                };
                entity.Plugins.Add(pluginEntity);
            }

            foreach (var uiAction in pluginDefinition.UiActionDefinitions)
            {
                if (uiAction is { Type: PluginUiActionType.OnSave, ActionFactory: not null })
                {
                    var pluginInstance = (IAgentKernelPlugin) LazyServiceProvider.LazyGetRequiredService(pluginDefinition.PluginType);

                    await pluginInstance.InitializeAsync(
                        new AgentKernelPluginContext
                        {
                            Configuration = pluginInput.Configuration,
                            Definition = pluginDefinition
                        }
                    );

                    await uiAction.ActionFactory(pluginInstance);
                }
            }

            pluginEntity.IsEnabled = pluginInput.IsEnabled;
            pluginEntity.Configuration = _agentPluginManager.MapConfiguration(
                pluginInput.Configuration,
                pluginEntity.Configuration,
                pluginDefinition.FieldDefinitions,
                encrypt: true,
                includeHidden: true
            );
        }

        var pluginsToRemove = entity.Plugins
            .Where(p => input.Plugins.All(ip => ip.PluginName != p.PluginName))
            .ToList();

        foreach (var pluginToRemove in pluginsToRemove)
        {
            entity.Plugins.Remove(pluginToRemove);
        }

        foreach (var mcpServer in entity.McpServers)
        {
            var mcpInput = input.McpServers.FirstOrDefault(m => m.Id == mcpServer.Id || (m.Id == null && m.Endpoint == mcpServer.Endpoint));
            if (mcpInput is not { OAuthStateKey: not null })
            {
                continue;
            }

            await CompleteMcpOAuthExchangeAsync(mcpServer, entity.Id, mcpInput.OAuthStateKey.Value);
        }

        if (input.Id.HasValue)
        {
            if (canManageAgents)
            {
                if (entity.UserId == Guid.Empty)
                {
                    entity.UserId = oldUserId;
                }

                if (entity.NodeId == Guid.Empty)
                {
                    entity.NodeId = oldNodeId;
                }
            }

            if (oldStatus == AgentStatus.Draft)
            {
                entity.Status = AgentStatus.Creating;
            }

            if (entity.Status == AgentStatus.Running && oldStatus != AgentStatus.Restarting)
            {
                entity.Status = AgentStatus.Restarting;
            }

            if (canManageAgents && entity.NodeId != oldNodeId)
            {
                var candidates = await GetNodeCandidatesAsync();
                var chosen = candidates.FirstOrDefault(x => x.Node.Id == entity.NodeId)
                             ?? throw new UserFriendlyException(L["NoAvailableNode"]);
                var oldNode = await _nodeRepository.GetAsync(oldNodeId);

                if (oldNode.Kind != chosen.Node.Kind)
                {
                    disabledPlugins = DisableUnsupportedPlugins(
                        input,
                        entity.Plugins,
                        previouslyEnabledPlugins,
                        chosen.Node.Kind
                    );
                }

                CheckPlacement(chosen, GetRequiredPlugins(input), entity.RequiredTags);

                if (await _agentRepository.AnyAsync(x => x.Id == entity.Id && x.Status == AgentStatus.Creating))
                {
                    throw new UserFriendlyException(L["AgentCannotBeMovedWhileCreating"]);
                }

                await DetachFromNodeAsync(entity, oldNode, chosen.Node);
            }
            else if (!entity.RequiredTags.ToHashSet().SetEquals(oldRequiredTags))
            {
                var currentNode = await _nodeRepository.GetAsync(entity.NodeId);
                CheckTags(currentNode, entity.RequiredTags);
            }

            if (entity.UserId != oldUserId)
            {
                entity.SkillAttachments.Clear();
                entity.AllowSkillProposals = false;
            }

            await ApplySkillsAsync(entity, input.SkillIds, userId);
            ApplySkillProposalSetting(entity, input.AllowSkillProposals, userId);
            await _agentRepository.UpdateAsync(entity);
        }
        else
        {
            var requiredPlugins = GetRequiredPlugins(input);
            var candidates = await GetNodeCandidatesAsync();

            Node selectedNode;

            if (canManageAgents && input.NodeId != Guid.Empty)
            {
                var chosen = candidates.FirstOrDefault(x => x.Node.Id == input.NodeId)
                             ?? throw new UserFriendlyException(L["NoAvailableNode"]);

                CheckPlacement(chosen, requiredPlugins, entity.RequiredTags);

                selectedNode = chosen.Node;
            }
            else
            {
                var preferredKind = _localAgentLauncher.IsEnabled
                    ? NodeKind.LocalWorker
                    : NodeKind.Docker;

                // Enrolled nodes need their workers started by hand, so they are only the fallback.
                selectedNode = candidates
                                   .Where(
                                       x => NodePlacement.IsAvailable(x.Node)
                                            && NodePlacement.HasCapacity(x.Node, x.AgentCount)
                                            && NodePlacement.GetMissingTags(x.Node, entity.RequiredTags).Count == 0
                                            && NodePlacement.GetMissingPlugins(x.Node, requiredPlugins).Count == 0
                                            && requiredPlugins.All(pluginName => SupportsPluginOnNodeKind(pluginName, x.Node.Kind))
                                   )
                                   .OrderBy(x => x.Node.IsEnrolled)
                                   .ThenByDescending(x => x.Node.Kind == preferredKind)
                                   .ThenBy(x => x.AgentCount)
                                   .Select(x => x.Node)
                                   .FirstOrDefault()
                               ?? throw new UserFriendlyException(L["NoAvailableNode"]);
            }

            entity.NodeId = selectedNode.Id;
            entity.UserId = canManageAgents && input.UserId != Guid.Empty ? input.UserId : userId;
            entity.Status = selectedNode.Kind == NodeKind.LocalWorker
                ? AgentStatus.Running
                : AgentStatus.Creating;
            entity.Version = await SettingProvider.GetOrNullAsync(OmniAgentSettings.Agent.LatestVersion) ?? "latest";

            await ApplySkillsAsync(entity, input.SkillIds, userId);
            ApplySkillProposalSetting(entity, input.AllowSkillProposals, userId);
            await _agentRepository.InsertAsync(entity);
        }

        await CurrentUnitOfWork!.SaveChangesAsync();

        await EnsureDefaultAutomationsAsync(entity);

        entity.Node = await _nodeRepository.GetAsync(entity.NodeId);

        EnsurePluginsSupportedByNode(input.Plugins, entity.Node.Kind);
        EnsureMcpServersSupportedByNode(input.McpServers, entity.Node.Kind);

        if (entity.Status == AgentStatus.Creating && entity.Node.Kind == NodeKind.LocalWorker)
        {
            entity.Status = AgentStatus.Running;
            await _agentRepository.UpdateAsync(entity);
            await CurrentUnitOfWork!.SaveChangesAsync();
        }

        switch (entity.Status)
        {
            case AgentStatus.Restarting:
                await _hangfireJobManager.EnqueueAsync<IAgentUpdateJob>(
                    new AgentUpdateJobArgs(entity.Id)
                    {
                        NewStatus = AgentStatus.Restarting
                    }
                );
                break;
            case AgentStatus.Creating:
                await _hangfireJobManager.EnqueueAsync<IAgentCreateJob>(new AgentCreateJobArgs(entity.Id));
                break;
        }

        var dto = await MapToMaskedDtoAsync(entity);
        dto.DisabledPlugins = disabledPlugins;

        return dto;
    }

    private async Task<AgentDto> MapToMaskedDtoAsync(Agent entity)
    {
        var dto = ObjectMapper.Map<Agent, AgentDto>(entity);

        foreach (var mcpServer in dto.McpServers)
        {
            McpServerSecrets.Mask(mcpServer);
        }

        await _agentModelProviderValidator.EnrichSnapshotAsync(dto.ModelConfig);

        return dto;
    }

    private static void ApplySkillProposalSetting(Agent entity, bool? allow, Guid userId)
    {
        // Ignored rather than rejected for others, as the setting is sent with every agent save.
        if (allow.HasValue && entity.UserId == userId)
        {
            entity.AllowSkillProposals = allow.Value;
        }
    }

    private async Task ApplySkillsAsync(Agent entity, List<Guid>? skillIds, Guid userId)
    {
        if (skillIds == null)
        {
            return;
        }

        var ids = skillIds.ToHashSet();

        if (entity.UserId != userId
            || await _agentSkillRepository.CountAsync(x => ids.Contains(x.Id) && x.UserId == userId) != ids.Count)
        {
            throw new EntityNotFoundException(typeof(AgentSkill));
        }

        var removed = entity.SkillAttachments.Where(x => !ids.Contains(x.SkillId)).ToList();

        foreach (var attachment in removed)
        {
            entity.SkillAttachments.Remove(attachment);
        }

        ids.ExceptWith(entity.SkillAttachments.Select(x => x.SkillId));

        foreach (var skillId in ids)
        {
            entity.SkillAttachments.Add(
                new AgentSkillAttachment()
                {
                    AgentId = entity.Id,
                    SkillId = skillId
                }
            );
        }
    }

    private sealed record NodeCandidate(Node Node, int AgentCount);

    private async Task DetachFromNodeAsync(Agent entity, Node oldNode, Node target)
    {
        if (oldNode.Kind == NodeKind.Docker)
        {
            if (entity.ContainerId != null && !await _containerRemover.TryRemoveAsync(oldNode, entity.Id))
            {
                throw new UserFriendlyException(L["NodeContainerRemovalFailed", oldNode.Name]);
            }
        }
        else
        {
            _localAgentLauncher.TryStop(entity.Id);
        }

        entity.ContainerId = null;
        entity.ClientTokenHash = null;

        if (target.Kind == NodeKind.Docker && entity.Status is AgentStatus.Running or AgentStatus.Restarting or AgentStatus.Error)
        {
            entity.Status = AgentStatus.Creating;
        }
    }

    private void CheckPlacement(NodeCandidate candidate, List<string> requiredPlugins, List<string> requiredTags)
    {
        var node = candidate.Node;

        if (node.IsDisabled)
        {
            throw new UserFriendlyException(L["NodeDisabledError", node.Name]);
        }

        if (node.OfflineSinceUtc != null)
        {
            throw new UserFriendlyException(L["NodeOfflineError", node.Name]);
        }

        if (!NodePlacement.HasCapacity(node, candidate.AgentCount))
        {
            throw new UserFriendlyException(L["NodeCapacityReached", node.Name]);
        }

        CheckTags(node, requiredTags);

        var missingPlugins = NodePlacement.GetMissingPlugins(node, requiredPlugins);

        if (missingPlugins.Count > 0)
        {
            throw new UserFriendlyException(L["NodeMissingCapabilities", node.Name, string.Join(", ", missingPlugins)]);
        }
    }

    private void CheckTags(Node node, List<string> requiredTags)
    {
        var missingTags = NodePlacement.GetMissingTags(node, requiredTags);

        if (missingTags.Count > 0)
        {
            throw new UserFriendlyException(L["NodeMissingTags", node.Name, string.Join(", ", missingTags)]);
        }
    }

    private async Task<bool> DisablesApprovalAsync(AgentPluginDefinition definition, AgentPluginUpsertDto input, AgentPlugin? existing)
    {
        if (!input.IsEnabled)
        {
            return false;
        }

        var tools = await LazyServiceProvider.LazyGetRequiredService<AgentPluginToolCatalog>().GetToolsAsync(definition.Name);

        return tools.Any(
            tool => !AgentPluginToolApproval.IsRequired(input.Configuration, tool.Name, tool.RequiresApprovalByDefault) &&
                    (existing is { IsEnabled: true }
                        ? AgentPluginToolApproval.IsRequired(existing.Configuration, tool.Name, tool.RequiresApprovalByDefault)
                        : tool.RequiresApprovalByDefault)
        );
    }

    // Allow rules, their order and the removal of stricter rules can all bypass approval, so they need the same permission as turning approval off.
    private void PrepareToolPolicies(Agent entity, List<AgentToolPolicyRule> oldRules, bool canApprove)
    {
        foreach (var rule in entity.ToolPolicies.Where(x => x.Id == Guid.Empty))
        {
            rule.Id = GuidGenerator.Create();
        }

        if (canApprove)
        {
            return;
        }

        var allowed = oldRules
            .Where(x => x.Effect == ToolPolicyEffect.Allow)
            .Select(JsonConvert.SerializeObject)
            .ToHashSet();
        var oldIds = oldRules.Select(x => x.Id).ToList();
        var keptIds = entity.ToolPolicies.Select(x => x.Id).Where(oldIds.Contains).ToList();
        var restrictions = entity.ToolPolicies.Select(JsonConvert.SerializeObject).ToHashSet();

        if (entity.ToolPolicies.Any(x => x.Effect == ToolPolicyEffect.Allow && !allowed.Contains(JsonConvert.SerializeObject(x)))
            || !keptIds.SequenceEqual(oldIds.Where(keptIds.Contains))
            || oldRules.Any(x => x.Effect != ToolPolicyEffect.Allow && !restrictions.Contains(JsonConvert.SerializeObject(x))))
        {
            throw new UserFriendlyException(L["AgentToolPolicyAllowRequiresPermission"]);
        }
    }

    private static List<string> GetRequiredPlugins(AgentUpsertDto input) =>
        input.Plugins
            .Where(x => x.IsEnabled)
            .Select(x => x.PluginName.ToLowerInvariant())
            .Distinct()
            .ToList();

    private bool SupportsPluginOnNodeKind(string pluginName, NodeKind nodeKind) =>
        _agentPluginManager.GetPluginDefinition(pluginName)?.SupportsNodeKind(nodeKind) != false;

    private void EnsurePluginsSupportedByNode(IEnumerable<AgentPluginUpsertDto> plugins, NodeKind nodeKind)
    {
        foreach (var plugin in plugins.Where(x => x.IsEnabled))
        {
            if (!SupportsPluginOnNodeKind(plugin.PluginName, nodeKind))
            {
                throw CreatePluginNodeKindException(plugin.PluginName, nodeKind);
            }
        }
    }

    private void EnsureMcpServersSupportedByNode(IEnumerable<AgentMcpServerUpsertDto> mcpServers, NodeKind nodeKind)
    {
        if (nodeKind == NodeKind.LocalWorker)
        {
            return;
        }

        var stdioServer = mcpServers.FirstOrDefault(
            x => x is { IsActive: true, TransportType: AgentMcpTransportType.Stdio }
        );

        if (stdioServer != null)
        {
            throw new UserFriendlyException(
                L["AgentStdioMcpNotSupportedOnNodeKind", stdioServer.Name, nodeKind.GetLocalizedName(L)]
            );
        }
    }

    private List<string> DisableUnsupportedPlugins(
        AgentUpsertDto input,
        ICollection<AgentPlugin> existingPlugins,
        HashSet<string> previouslyEnabledPlugins,
        NodeKind targetNodeKind)
    {
        var disabledPlugins = new List<string>();

        foreach (var plugin in input.Plugins.Where(x => x.IsEnabled))
        {
            if (SupportsPluginOnNodeKind(plugin.PluginName, targetNodeKind))
            {
                continue;
            }

            if (!previouslyEnabledPlugins.Contains(plugin.PluginName))
            {
                throw CreatePluginNodeKindException(plugin.PluginName, targetNodeKind);
            }

            plugin.IsEnabled = false;
            disabledPlugins.Add(plugin.PluginName);

            var existing = existingPlugins.FirstOrDefault(x => x.PluginName == plugin.PluginName);
            if (existing != null)
            {
                existing.IsEnabled = false;
            }
        }

        return disabledPlugins;
    }

    private UserFriendlyException CreatePluginNodeKindException(string pluginName, NodeKind nodeKind)
    {
        var definition = _agentPluginManager.GetPluginDefinition(pluginName);
        var displayName = definition == null
            ? pluginName
            : definition.DisplayName.Localize(LazyServiceProvider.LazyGetRequiredService<IStringLocalizerFactory>()).Value;

        return new UserFriendlyException(
            L["AgentPluginNotSupportedOnNodeKind", displayName, nodeKind.GetLocalizedName(L)]
        );
    }

    private async Task<List<NodeCandidate>> GetNodeCandidatesAsync()
    {
        var nodes = await AsyncExecuter.ToListAsync(
            (await _nodeRepository.GetQueryableAsync()).Include(x => x.Agents).AsNoTracking()
        );

        return nodes
            .Select(node => new NodeCandidate(node, node.Agents.Count(a => a.Status != AgentStatus.Suspended)))
            .ToList();
    }

    private void MergeAgentCollections(AgentUpsertDto input, Agent entity)
    {
        CollectionMerger.MergeByKey(
            entity.McpServers,
            input.McpServers,
            x => x.Id ?? Guid.Empty,
            x => x.Id,
            (source, destination) =>
            {
                var headers = McpServerSecrets.MergeHeaders(source, destination);
                ObjectMapper.Map(source, destination);
                destination.Headers = headers;
            },
            source => ObjectMapper.Map<AgentMcpServerUpsertDto, AgentMcpServer>(source)
        );
    }

    private async Task EnsureDefaultAutomationsAsync(Agent entity)
    {
        await EnsureDefaultEventAutomationAsync(
            entity,
            "WebChat",
            "ChatMessageReceived",
            "DefaultChatAutomation",
            "Reply to the user's chat message in plain text. The incoming message text is available in the event data as MessageText."
        );
        await EnsureDefaultEventAutomationAsync(
            entity,
            "AgentMessaging",
            "AgentTaskReceived",
            "DefaultAgentTaskAutomation",
            "Carry out the task in the event data field TaskText; extra input is in ContextJson. Reply with the result only, in plain text. The agent that sent the task receives your reply as the result."
        );
        await EnsureDefaultEventAutomationAsync(
            entity,
            "AgentMessaging",
            "AgentMessageReceived",
            "DefaultAgentMessageAutomation",
            "Read the message in the event data field TaskText, sent by the agent named in FromAgentName. If it asks for something, answer briefly in plain text."
        );
    }

    private async Task EnsureDefaultEventAutomationAsync(
        Agent entity,
        string pluginName,
        string eventName,
        string localizationKeyPrefix,
        string stepDescription)
    {
        var pluginEnabled = entity.Plugins.Any(
            x => x.IsEnabled && string.Equals(x.PluginName, pluginName, StringComparison.OrdinalIgnoreCase)
        );

        if (!pluginEnabled)
        {
            return;
        }

        var agentAutomations = (await _automationRepository.GetListAsync())
            .Where(x => x.Steps.Any(s => s.TargetAgentId == entity.Id))
            .ToList();

        var hasAutomation = agentAutomations.Any(
            x => x.Type == AutomationType.EventTriggered &&
                 string.Equals(x.TriggerEventName, eventName, StringComparison.OrdinalIgnoreCase)
        );

        if (hasAutomation)
        {
            return;
        }

        await _automationRepository.InsertAsync(
            new Automation(GuidGenerator.Create())
            {
                UserId = entity.UserId,
                Name = L[$"{localizationKeyPrefix}Name"],
                Description = L[$"{localizationKeyPrefix}Description"],
                Type = AutomationType.EventTriggered,
                TriggerEventName = eventName,
                IsActive = true,
                IsSystem = true,
                Status = AutomationStatus.Pending,
                StepMode = StepExecutionMode.Sequential,
                Steps =
                [
                    new AutomationStep
                    {
                        Order = 1,
                        TargetAgentId = entity.Id,
                        Name = L[$"{localizationKeyPrefix}Name"],
                        Description = stepDescription,
                        ExecutionType = AutomationStepExecutionType.AIAssisted
                    }
                ]
            },
            autoSave: false
        );
    }

    [Authorize]
    public async Task DeleteAsync(Guid id)
    {
        var canDeleteAny = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Delete);
        var userId = CurrentUser.GetId();

        var entity = canDeleteAny
            ? await _agentRepository.GetAsync(id)
            : await _agentRepository.GetAsync(x => x.Id == id && x.UserId == userId);

        await _agentRepository.DeleteAsync(entity);
        await _resourceShareRepository.DeleteAsync(
            x => x.ResourceType == ResourceType.Agent && x.ResourceId == id
        );

        await CurrentUnitOfWork!.SaveChangesAsync();

        await _hangfireJobManager.EnqueueAsync<IAgentDeleteJob>(new AgentDeleteJobArgs(id));
    }

    [Authorize(OmniAgentPermissions.Agents.Upsert)]
    public async Task UpgradeAllAgentVersionsAsync()
    {
        var latestVersion = await _agentUpgradeManager.GetLatestVersionAsync();

        if (string.IsNullOrEmpty(latestVersion))
        {
            return;
        }

        using var disableConcurrency = DataFilter.Disable<IHasConcurrencyStamp>();

        var entities = await _agentRepository.GetListAsync(
            x => x.Status != AgentStatus.Suspended
                 && x.Status != AgentStatus.Draft
                 && x.Version != latestVersion
        );

        foreach (var entity in entities)
        {
            await _agentUpgradeManager.UpgradeAsync(entity, latestVersion);
        }
    }

    [Authorize]
    [RemoteService(AllowedNames = [OmniAgentRemoteServiceConsts.RemoteServiceName, OmniAgentRemoteServiceConsts.RemotePublicServiceName])]
    public async Task UpgradeAgentVersionAsync(Guid id)
    {
        using var disableConcurrency = DataFilter.Disable<IHasConcurrencyStamp>();

        var hasPermission = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Upsert);
        var userId = CurrentUser.GetId();

        var entity = await _agentRepository.GetAsync(
            x => x.Id == id
                 && (hasPermission || x.UserId == userId)
                 && x.Status != AgentStatus.Suspended && x.Status != AgentStatus.Draft
        );

        var latestVersion = await _agentUpgradeManager.GetLatestVersionAsync();

        if (string.IsNullOrEmpty(latestVersion) || entity.Version == latestVersion)
        {
            throw new UserFriendlyException(L["AgentAlreadyUpToDate"]);
        }

        await _agentUpgradeManager.UpgradeAsync(entity, latestVersion);
    }

    [Authorize]
    [RemoteService(AllowedNames = [OmniAgentRemoteServiceConsts.RemoteServiceName, OmniAgentRemoteServiceConsts.RemotePublicServiceName])]
    public async Task StartAgentAsync(Guid id)
    {
        var hasPermission = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Upsert);
        var userId = CurrentUser.GetId();

        var entity = await _agentRepository.GetAsync(x => x.Id == id && (hasPermission || x.UserId == userId));

        if (entity.Status is not (AgentStatus.Stopped or AgentStatus.Error))
        {
            throw new UserFriendlyException(L["AgentCannotBeStarted", entity.Status]);
        }

        await _hangfireJobManager.EnqueueAsync<IAgentUpdateJob>(
            new AgentUpdateJobArgs(entity.Id)
            {
                NewStatus = AgentStatus.Running
            }
        );
    }

    [Authorize]
    [RemoteService(AllowedNames = [OmniAgentRemoteServiceConsts.RemoteServiceName, OmniAgentRemoteServiceConsts.RemotePublicServiceName])]
    public async Task StopAgentAsync(Guid id)
    {
        var hasPermission = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Upsert);
        var userId = CurrentUser.GetId();

        var entity = await _agentRepository.GetAsync(x => x.Id == id && (hasPermission || x.UserId == userId));

        if (entity.Status != AgentStatus.Running)
        {
            throw new UserFriendlyException(L["AgentCannotBeStopped", entity.Status]);
        }

        await _hangfireJobManager.EnqueueAsync<IAgentUpdateJob>(
            new AgentUpdateJobArgs(entity.Id)
            {
                NewStatus = AgentStatus.Stopped
            }
        );
    }

    [Authorize(OmniAgentPermissions.AgentApp.Default)]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemoteClientServiceName)]
    [DisableAuditing]
    public async Task<AgentDto> GetForClientAsync(Guid id)
    {
        CheckCallerAgent(id);

        var entity = await _agentRepository.GetAsync(
            id,
            q => q.Include(x => x.ModelConfig)
                .Include(x => x.McpServers)
                .Include(x => x.Plugins)
                .Include(x => x.Node)
        );

        var dto = ObjectMapper.Map<Agent, AgentDto>(entity);
        dto.Automations = (await _automationRepository.GetListAsync(x => x.IsActive))
            .Where(x => x.Steps.Any(s => s.TargetAgentId == entity.Id))
            .Select(x => ObjectMapper.Map<Automation, AutomationDto>(x))
            .ToList();
        var ownerTimeZone = await LazyServiceProvider.LazyGetRequiredService<ISettingManager>()
            .GetOrNullForUserAsync(TimingSettingNames.TimeZone, entity.UserId);
        var maxModelRequestsPerStep = await SettingProvider.GetAsync<int>(OmniAgentSettings.Agent.Automation.MaxModelRequestsPerStep);
        foreach (var automation in dto.Automations)
        {
            automation.TimeZone = ownerTimeZone;
            automation.MaxModelRequestsPerStep ??= maxModelRequestsPerStep;
        }

        dto.Skills = await AsyncExecuter.ToListAsync(
            (await _agentSkillAttachmentRepository.GetQueryableAsync()).ToSkillDtos(entity.Id, entity.UserId)
        );
        dto.ModelConfig.ApiKey = _stringEncryptionService.Decrypt(entity.ModelConfig.ApiKey);
        dto.ModelConfig.ApiSecret = _stringEncryptionService.Decrypt(entity.ModelConfig.ApiSecret);
        dto.ModelConfig.ImageApiKey = _stringEncryptionService.Decrypt(entity.ModelConfig.ImageApiKey);
        dto.ModelConfig.ImageApiSecret = _stringEncryptionService.Decrypt(entity.ModelConfig.ImageApiSecret);
        dto.ModelConfig.VideoApiKey = _stringEncryptionService.Decrypt(entity.ModelConfig.VideoApiKey);
        dto.ModelConfig.VideoApiSecret = _stringEncryptionService.Decrypt(entity.ModelConfig.VideoApiSecret);
        dto.ModelConfig.AudioApiKey = _stringEncryptionService.Decrypt(entity.ModelConfig.AudioApiKey);
        dto.ModelConfig.AudioApiSecret = _stringEncryptionService.Decrypt(entity.ModelConfig.AudioApiSecret);
        dto.ModelConfig.EmbeddingApiKey = _stringEncryptionService.Decrypt(entity.ModelConfig.EmbeddingApiKey);
        dto.ModelConfig.EmbeddingApiSecret = _stringEncryptionService.Decrypt(entity.ModelConfig.EmbeddingApiSecret);

        foreach (var plugin in entity.Plugins)
        {
            var pluginDefinition = _agentPluginManager.GetPluginDefinition(plugin.PluginName);
            if (pluginDefinition == null)
            {
                continue;
            }

            var pluginDto = dto.Plugins.First(p => p.PluginName == plugin.PluginName);
            pluginDto.Configuration = _agentPluginManager.DecryptConfiguration(
                plugin.Configuration,
                pluginDefinition.FieldDefinitions
            );
        }

        foreach (var mcpServer in entity.McpServers)
        {
            var mcpServerDto = dto.McpServers.First(s => s.Id == mcpServer.Id);

            if (mcpServer.GetProperty<string>("OAuthAccessToken") is { } accessToken && !string.IsNullOrEmpty(accessToken))
            {
                mcpServerDto.SetProperty("OAuthAccessToken", _stringEncryptionService.Decrypt(accessToken));
            }

            if (mcpServer.GetProperty<string>("OAuthRefreshToken") is { } refreshToken && !string.IsNullOrEmpty(refreshToken))
            {
                mcpServerDto.SetProperty("OAuthRefreshToken", _stringEncryptionService.Decrypt(refreshToken));
            }

            if (mcpServer.GetProperty<string>("OAuthClientId") is { } clientId && !string.IsNullOrEmpty(clientId))
            {
                mcpServerDto.SetProperty("OAuthClientId", _stringEncryptionService.Decrypt(clientId));
            }

            if (mcpServer.GetProperty<DateTime>("OAuthExpiresAt") is var expiresAt)
            {
                mcpServerDto.SetProperty("OAuthExpiresAt", expiresAt);
            }

            if (mcpServer.GetProperty<string>("OAuthTokenEndpoint") is { } tokenEndpoint && !string.IsNullOrEmpty(tokenEndpoint))
            {
                mcpServerDto.SetProperty("OAuthTokenEndpoint", tokenEndpoint);
            }
        }

        await _agentModelProviderValidator.EnrichSnapshotAsync(dto.ModelConfig);

        if (!await _agentHostAccessChecker.IsGrantedForUserAsync(entity.UserId))
        {
            _agentHostAccessChecker.RemoveHostAccess(dto);
        }

        return dto;
    }

    [Authorize]
    public async Task<string> GetContainerLogsAsync(Guid id, int tail = 200)
    {
        var hasPermission = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Upsert);
        var userId = CurrentUser.GetId();

        var entity = await _agentRepository.GetAsync(
            x => x.Id == id && (hasPermission || x.UserId == userId),
            q => q.Include(x => x.Node)
        );

        if (entity.Node.Kind != NodeKind.Docker || entity.ContainerId == null)
        {
            throw new UserFriendlyException(L["AgentContainerLogsNotAvailable"]);
        }

        string? logs = null;

        try
        {
            logs = await _containerLogReader.ReadAsync(entity.Node, entity.Id, Math.Clamp(tail, 1, 1000));
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "Could not read container logs of agent {AgentId}", entity.Id);
        }

        return logs ?? throw new UserFriendlyException(L["AgentContainerLogsFailed"]);
    }

    [Authorize(OmniAgentPermissions.Agents.Upsert)]
    public async Task<string> RegenerateClientTokenAsync(Guid id)
    {
        using var disableConcurrency = DataFilter.Disable<IHasConcurrencyStamp>();

        var entity = await _agentRepository.GetAsync(x => x.Id == id, q => q.Include(x => x.Node));

        if (entity.Node.Kind == NodeKind.Docker || _localAgentLauncher.Manages(entity.Node))
        {
            throw new UserFriendlyException(L["AgentClientTokenManagedAutomatically"]);
        }

        var token = AgentClientTokens.Issue(entity);

        await _agentRepository.UpdateAsync(entity);
        await CurrentUnitOfWork!.SaveChangesAsync();

        return token;
    }

    private async Task CompleteMcpOAuthExchangeAsync(AgentMcpServer mcpServer, Guid agentId, Guid authId)
    {
        var tokensJson = await _authCache.GetAsync($"McpOAuth:{authId}:tokens");
        if (string.IsNullOrEmpty(tokensJson))
        {
            return;
        }

        var tokenResponse = JsonConvert.DeserializeObject<JObject>(tokensJson);
        if (tokenResponse == null || string.IsNullOrEmpty(tokenResponse.Value<string>("access_token")))
        {
            return;
        }

        var dataJson = await _authCache.GetAsync($"McpOAuth:{authId}");
        if (string.IsNullOrEmpty(dataJson))
        {
            return;
        }

        var data = JsonConvert.DeserializeObject<JObject>(dataJson);
        if (data == null)
        {
            return;
        }

        var storedAgentId = data.Value<string>("agentId") is { } agentIdStr && Guid.TryParse(agentIdStr, out var parsedAgentId)
            ? parsedAgentId
            : (Guid?) null;
        var endpoint = data.Value<string>("endpoint");
        var clientId = data.Value<string>("clientId");
        var tokenEndpoint = data.Value<string>("tokenEndpoint");
        if (string.IsNullOrEmpty(endpoint) || (agentId != Guid.Empty && agentId != storedAgentId))
        {
            return;
        }

        if (!string.IsNullOrEmpty(clientId))
        {
            mcpServer.SetProperty("OAuthClientId", _stringEncryptionService.Encrypt(clientId));
        }

        if (!string.IsNullOrEmpty(tokenEndpoint))
        {
            mcpServer.SetProperty("OAuthTokenEndpoint", tokenEndpoint);
        }

        if (tokenResponse.Value<string>("access_token") is { } accessToken && !string.IsNullOrEmpty(accessToken))
        {
            mcpServer.SetProperty("OAuthAccessToken", _stringEncryptionService.Encrypt(accessToken));
        }

        if (tokenResponse.Value<string>("refresh_token") is { } refreshToken && !string.IsNullOrEmpty(refreshToken))
        {
            mcpServer.SetProperty("OAuthRefreshToken", _stringEncryptionService.Encrypt(refreshToken));
        }

        if (tokenResponse.Value<long?>("expires_in") is { } expiresIn)
        {
            mcpServer.SetProperty("OAuthExpiresAt", DateTime.UtcNow.AddSeconds(expiresIn));
        }

        await _authCache.RemoveAsync($"McpOAuth:{authId}");
        await _authCache.RemoveAsync($"McpOAuth:{authId}:tokens");
    }
}