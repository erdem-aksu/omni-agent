using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using OmniAgent.Agents.Approvals;
using OmniAgent.Agents.Plugins;
using OmniAgent.Chats;
using OmniAgent.Data;
using OmniAgent.Nodes;
using OmniAgent.Permissions;
using OmniAgent.Sharing;
using Volo.Abp;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Users;

namespace OmniAgent.Agents;

public class ApprovalAppService : OmniAgentAppService, IApprovalAppService
{
    private readonly IRepository<AgentPlugin, Guid> _agentPluginRepository;
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly IRepository<Node, Guid> _nodeRepository;
    private readonly IRepository<ApprovalRequest, Guid> _approvalRequestRepository;
    private readonly IRepository<ChatSession, Guid> _chatSessionRepository;
    private readonly IRepository<AgentLog, Guid> _agentLogRepository;
    private readonly ApprovalDecisionManager _approvalDecisionManager;
    private readonly AgentApprovalAccessPolicy _approvalAccessPolicy;
    private readonly AgentAccessPolicy _agentAccessPolicy;
    private readonly NodeTokenResolver _nodeTokenResolver;
    private readonly AgentPluginManager _agentPluginManager;

    public ApprovalAppService(
        IRepository<AgentPlugin, Guid> agentPluginRepository,
        IRepository<Agent, Guid> agentRepository,
        IRepository<Node, Guid> nodeRepository,
        IRepository<ApprovalRequest, Guid> approvalRequestRepository,
        IRepository<ChatSession, Guid> chatSessionRepository,
        IRepository<AgentLog, Guid> agentLogRepository,
        ApprovalDecisionManager approvalDecisionManager,
        AgentApprovalAccessPolicy approvalAccessPolicy,
        AgentAccessPolicy agentAccessPolicy,
        NodeTokenResolver nodeTokenResolver,
        AgentPluginManager agentPluginManager)
    {
        _agentPluginRepository = agentPluginRepository;
        _agentRepository = agentRepository;
        _nodeRepository = nodeRepository;
        _approvalRequestRepository = approvalRequestRepository;
        _chatSessionRepository = chatSessionRepository;
        _agentLogRepository = agentLogRepository;
        _approvalDecisionManager = approvalDecisionManager;
        _approvalAccessPolicy = approvalAccessPolicy;
        _agentAccessPolicy = agentAccessPolicy;
        _nodeTokenResolver = nodeTokenResolver;
        _agentPluginManager = agentPluginManager;
    }

    [Authorize(OmniAgentPermissions.Agents.Default)]
    public async Task<GridPagedResultDto<ApprovalRequestDto>> GetPendingGridPagedListAsync(GridPagedResultRequestDto input)
    {
        var query = await GetPendingQueryAsync(null);

        if (input.Sorts.Count == 0)
        {
            input.Sorts.Add(
                new GridPagedResultRequestDto.GridSortDescriptor
                {
                    Property = nameof(ApprovalRequestDto.RequestedAtUtc),
                    SortOrder = GridPagedResultRequestDto.GridSortOrder.Ascending
                }
            );
        }

        return await query.ToPagedResultAsync(input, AsyncExecuter);
    }

    [Authorize]
    public async Task<List<ApprovalRequestDto>> GetPendingByChatSessionAsync(Guid chatSessionId) =>
        await AsyncExecuter.ToListAsync((await GetPendingQueryAsync(chatSessionId)).OrderBy(x => x.RequestedAtUtc));

    [Authorize(OmniAgentPermissions.Agents.Default)]
    public async Task<List<FileApprovalRequestDto>> GetPendingFileListAsync() =>
        (await GetFileApprovalSourcesAsync())
        .SelectMany(
            source => LocalAccessGuard.ListPendingApprovals(source.DirectoryPath)
                .Select(
                    pending => new FileApprovalRequestDto
                    {
                        Id = pending.Id,
                        Action = pending.Action,
                        RequestedAtUtc = pending.RequestedAtUtc,
                        DirectoryPath = pending.DirectoryPath,
                        AgentName = string.Join(", ", source.AgentNames),
                        PluginName = string.Join(", ", source.PluginNames)
                    }
                )
        )
        .OrderBy(x => x.RequestedAtUtc)
        .ToList();

    [Authorize]
    public async Task DecideAsync(ApprovalDecideDto input)
    {
        var entity = await _approvalDecisionManager.FindAsync(x => x.Id == input.Id);

        if (entity == null || !await CanDecideForRequestAsync(entity))
        {
            throw new UserFriendlyException(L["ApprovalRequestNotFound"]);
        }

        if (input.Approved && entity.AnswerRequired && string.IsNullOrWhiteSpace(input.Answer))
        {
            throw new UserFriendlyException(L["ApprovalAnswerRequired"]);
        }

        if (!await _approvalDecisionManager.TryDecideAsync(entity, input.Approved, CurrentUser.Id, CurrentUser.UserName, input.Answer))
        {
            throw new UserFriendlyException(L["ApprovalRequestNotFound"]);
        }
    }

    [Authorize(OmniAgentPermissions.Agents.Default)]
    public async Task DecideFileAsync(FileApprovalDecideDto input)
    {
        var directoryPath = Path.GetFullPath(input.DirectoryPath.Trim());

        var source = (await GetFileApprovalSourcesAsync()).FirstOrDefault(x => PathComparer.Equals(x.DirectoryPath, directoryPath))
                     ?? throw new UserFriendlyException(L["ApprovalDirectoryNotConfigured"]);

        var pending = LocalAccessGuard.ListPendingApprovals(directoryPath).FirstOrDefault(x => x.Id == input.Id);

        if (pending == null || !LocalAccessGuard.DecideApproval(directoryPath, input.Id, input.Approved))
        {
            throw new UserFriendlyException(L["ApprovalRequestNotFound"]);
        }

        await _agentLogRepository.InsertManyAsync(
            source.AgentIds.Select(
                agentId => new AgentLog(GuidGenerator.Create())
                {
                    AgentId = agentId,
                    Message = ApprovalDecisionManager.FormatAuditMessage(CurrentUser.UserName, input.Approved, pending.Action)
                }
            )
        );
    }

    [Authorize(OmniAgentPermissions.AgentApp.Default)]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemoteClientServiceName)]
    [DisableAuditing]
    public async Task<Guid> CreateForClientAsync(ApprovalCreateDto input)
    {
        CheckCallerAgent(input.AgentId);

        var node = await GetNodeByTokenAsync(input.Token);

        if (!Guid.TryParseExact(input.ExternalId, "N", out _))
        {
            throw new UserFriendlyException(L["ApprovalExternalIdInvalid"]);
        }

        if (!await _agentRepository.AnyAsync(x => x.Id == input.AgentId && x.NodeId == node.Id))
        {
            throw new UserFriendlyException(L["NodeTokenInvalid"]);
        }

        var existing = await _approvalRequestRepository.FindAsync(x => x.ExternalId == input.ExternalId);

        if (existing != null)
        {
            return existing.AgentId == input.AgentId
                ? existing.Id
                : throw new UserFriendlyException(L["ApprovalExternalIdInvalid"]);
        }

        var chatSessionId = input.ChatSessionId;

        if (chatSessionId.HasValue
            && !await _chatSessionRepository.AnyAsync(
                x => x.Id == chatSessionId && (x.AgentId == input.AgentId || x.Participants.Any(p => p.AgentId == input.AgentId))
            ))
        {
            chatSessionId = null;
        }

        var requestedAtUtc = Clock.Now;
        var latestExpiry = requestedAtUtc.AddSeconds(ApprovalDecisionManager.MaxLifetimeSeconds);
        var expiresAtUtc = input.ExpiresAtUtc.UtcDateTime;

        var entity = await _approvalRequestRepository.InsertAsync(
            new ApprovalRequest
            {
                ExternalId = input.ExternalId,
                AgentId = input.AgentId,
                NodeId = node.Id,
                ChatSessionId = chatSessionId,
                OwnerUserId = input.OwnerUserId,
                PluginName = input.PluginName,
                Action = input.Action,
                AnswerRequired = input.AnswerRequired,
                Status = ApprovalRequestStatus.Pending,
                RequestedAtUtc = requestedAtUtc,
                ExpiresAtUtc = expiresAtUtc > latestExpiry ? latestExpiry : expiresAtUtc
            },
            autoSave: true
        );

        return entity.Id;
    }

    [Authorize(OmniAgentPermissions.AgentApp.Default)]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemoteClientServiceName)]
    [DisableAuditing]
    public async Task<ApprovalClientDecisionDto> GetDecisionForClientAsync(ApprovalDecisionDto input)
    {
        var node = await GetNodeByTokenAsync(input.Token);

        var entity = await _approvalDecisionManager.FindAsync(x => x.ExternalId == input.ExternalId);

        if (entity == null || entity.NodeId != node.Id || entity.AgentId != GetCallerAgentId())
        {
            return new ApprovalClientDecisionDto { Status = ApprovalRequestStatus.Expired };
        }

        var status = await GetStatusAsync(entity);

        return new ApprovalClientDecisionDto
        {
            Status = status,
            Answer = status == ApprovalRequestStatus.Approved ? entity.Answer : null
        };
    }

    private async Task<IQueryable<ApprovalRequestDto>> GetPendingQueryAsync(Guid? chatSessionId)
    {
        var userId = CurrentUser.GetId();
        var access = await _agentAccessPolicy.GetScopeAsync(userId, ResourceCapability.Approve);
        var approverAgentIds = access.CanAccessAll ? [] : await _approvalAccessPolicy.GetApproverAgentIdsAsync(userId);
        var now = Clock.Now;

        return
            from request in await _approvalRequestRepository.GetQueryableAsync()
            join agent in await _agentRepository.GetQueryableAsync() on request.AgentId equals agent.Id into agents
            from agent in agents.DefaultIfEmpty()
            join node in await _nodeRepository.GetQueryableAsync() on request.NodeId equals node.Id into nodes
            from node in nodes.DefaultIfEmpty()
            where request.Status == ApprovalRequestStatus.Pending
                  && request.ExpiresAtUtc > now
                  && (chatSessionId == null || request.ChatSessionId == chatSessionId)
                  && (access.CanAccessAll
                      || request.OwnerUserId == userId
                      || (agent != null
                          && (agent.UserId == userId
                              || approverAgentIds.Contains(agent.Id)
                              || access.SharedAgentIds.Contains(agent.Id))))
            select new ApprovalRequestDto
            {
                Id = request.Id,
                Action = request.Action,
                AnswerRequired = request.AnswerRequired,
                RequestedAtUtc = request.RequestedAtUtc,
                ExpiresAtUtc = request.ExpiresAtUtc,
                AgentName = agent.Name,
                PluginName = request.PluginName,
                NodeName = node.Name
            };
    }

    private async Task<bool> CanDecideForAllAsync() =>
        (await _agentAccessPolicy.GetScopeAsync(CurrentUser.GetId(), ResourceCapability.Approve)).CanAccessAll;

    private Task<bool> CanDecideForRequestAsync(ApprovalRequest request) =>
        _approvalAccessPolicy.CanDecideForWebUserAsync(request, CurrentUser.Id);

    private async Task<ApprovalRequestStatus> GetStatusAsync(ApprovalRequest entity)
    {
        if (entity.Status != ApprovalRequestStatus.Pending || entity.ExpiresAtUtc > Clock.Now)
        {
            return entity.Status;
        }

        await _approvalDecisionManager.TryDecideAsync(entity, false, null, null);

        return (await _approvalDecisionManager.FindAsync(x => x.Id == entity.Id))?.Status
               ?? ApprovalRequestStatus.Expired;
    }

    private async Task<Node> GetNodeByTokenAsync(string? token) =>
        await _nodeTokenResolver.FindByTokenAsync(token)
        ?? throw new UserFriendlyException(L["NodeTokenInvalid"]);

    // The approval settings live in the plugin's configuration column, so they are read after the query.
    private async Task<List<FileApprovalSource>> GetFileApprovalSourcesAsync()
    {
        var canDecideForAll = await CanDecideForAllAsync();
        var userId = CurrentUser.GetId();
        var approvalPluginNames = _agentPluginManager.GetAllPluginDefinitions()
            .Where(x => x.FieldDefinitions.Any(f => f.Name == "ApprovalDirectory"))
            .Select(x => x.Name)
            .ToList();

        var plugins = await AsyncExecuter.ToListAsync(
            (await _agentPluginRepository.GetQueryableAsync())
            .Where(x => approvalPluginNames.Contains(x.PluginName))
            .Select(x => new { x.AgentId, AgentName = x.Agent.Name, AgentUserId = x.Agent.UserId, x.PluginName, x.Configuration })
        );

        return plugins
            .Select(
                x => new
                {
                    x.AgentId,
                    x.AgentName,
                    x.AgentUserId,
                    x.PluginName,
                    ApprovalDirectory = x.Configuration.GetValueOrDefaultAs<string>("ApprovalDirectory")?.Trim()
                }
            )
            .Where(x => !string.IsNullOrWhiteSpace(x.ApprovalDirectory))
            .GroupBy(x => Path.GetFullPath(x.ApprovalDirectory!), PathComparer)
            .Where(group => canDecideForAll || group.All(x => x.AgentUserId == userId))
            .Select(
                group => new FileApprovalSource(
                    group.Key,
                    group.Select(x => x.AgentId).Distinct().ToList(),
                    group.Select(x => x.AgentName).Distinct().ToList(),
                    group.Select(x => x.PluginName).Distinct().ToList()
                )
            )
            .ToList();
    }

    private static IEqualityComparer<string> PathComparer =>
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    private sealed record FileApprovalSource(
        string DirectoryPath,
        List<Guid> AgentIds,
        List<string> AgentNames,
        List<string> PluginNames);
}