using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using OmniAgent.Agents.Plugins;
using OmniAgent.Data;
using OmniAgent.Nodes;
using OmniAgent.Permissions;
using Volo.Abp;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Timing;
using Volo.Abp.Users;

namespace OmniAgent.Agents;

public class ApprovalAppService : OmniAgentAppService, IApprovalAppService
{
    private readonly IRepository<AgentPlugin, Guid> _agentPluginRepository;
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly IRepository<Node, Guid> _nodeRepository;
    private readonly IRepository<ApprovalRequest, Guid> _approvalRequestRepository;
    private readonly IRepository<AgentLog, Guid> _agentLogRepository;
    private readonly IClock _clock;
    private readonly ApprovalDecisionManager _approvalDecisionManager;
    private readonly NodeTokenResolver _nodeTokenResolver;

    public ApprovalAppService(
        IRepository<AgentPlugin, Guid> agentPluginRepository,
        IRepository<Agent, Guid> agentRepository,
        IRepository<Node, Guid> nodeRepository,
        IRepository<ApprovalRequest, Guid> approvalRequestRepository,
        IRepository<AgentLog, Guid> agentLogRepository,
        IClock clock,
        ApprovalDecisionManager approvalDecisionManager,
        NodeTokenResolver nodeTokenResolver)
    {
        _nodeTokenResolver = nodeTokenResolver;
        _approvalDecisionManager = approvalDecisionManager;
        _agentPluginRepository = agentPluginRepository;
        _agentRepository = agentRepository;
        _nodeRepository = nodeRepository;
        _approvalRequestRepository = approvalRequestRepository;
        _agentLogRepository = agentLogRepository;
        _clock = clock;
    }

    [Authorize(OmniAgentPermissions.Agents.Default)]
    public async Task<List<ApprovalRequestDto>> GetPendingAsync()
    {
        var ownedAgentIds = await GetRestrictedAgentIdsAsync();
        var fileRequests = await GetPendingFileRequestsAsync(ownedAgentIds);
        var databaseRequests = await GetPendingDatabaseRequestsAsync(ownedAgentIds);

        return fileRequests
            .Concat(databaseRequests)
            .OrderBy(x => x.RequestedAtUtc)
            .ToList();
    }

    [Authorize(OmniAgentPermissions.Agents.Default)]
    public async Task DecideAsync(ApprovalDecideDto input)
    {
        var ownedAgentIds = await GetRestrictedAgentIdsAsync();

        if (input.RequestId.HasValue)
        {
            await DecideDatabaseRequestAsync(input.RequestId.Value, input.Approved, ownedAgentIds);
            return;
        }

        var sources = await GetApprovalSourcesAsync(ownedAgentIds);
        var directoryPath = Path.GetFullPath(input.DirectoryPath.Trim());

        var source = sources.FirstOrDefault(x => PathsEqual(x.DirectoryPath, directoryPath))
                     ?? throw new UserFriendlyException(L["ApprovalDirectoryNotConfigured"]);

        var pending = LocalAccessGuard.ListPendingApprovals(directoryPath).FirstOrDefault(x => x.Id == input.Id);

        if (pending == null || !LocalAccessGuard.DecideApproval(directoryPath, input.Id, input.Approved))
        {
            throw new UserFriendlyException(L["ApprovalRequestNotFound"]);
        }

        foreach (var agentId in source.AgentIds)
        {
            await _agentLogRepository.InsertAsync(
                new AgentLog(GuidGenerator.Create())
                {
                    AgentId = agentId,
                    Message = ApprovalDecisionManager.FormatAuditMessage(CurrentUser.UserName, input.Approved, pending.Action)
                }
            );
        }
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

        var agent = await _agentRepository.FindAsync(x => x.Id == input.AgentId);

        if (agent == null || agent.NodeId != node.Id)
        {
            throw new UserFriendlyException(L["NodeTokenInvalid"]);
        }

        var existing = await _approvalRequestRepository.FindAsync(x => x.ExternalId == input.ExternalId);

        if (existing != null)
        {
            return existing.Id;
        }

        var entity = new ApprovalRequest
        {
            ExternalId = input.ExternalId,
            AgentId = input.AgentId,
            NodeId = node.Id,
            PluginName = input.PluginName,
            Action = input.Action,
            Status = ApprovalRequestStatus.Pending,
            RequestedAtUtc = _clock.Now,
            ExpiresAtUtc = input.ExpiresAtUtc.UtcDateTime
        };

        var latestExpiry = entity.RequestedAtUtc.AddSeconds(ApprovalDecisionManager.MaxLifetimeSeconds);

        if (entity.ExpiresAtUtc > latestExpiry)
        {
            entity.ExpiresAtUtc = latestExpiry;
        }

        await _approvalRequestRepository.InsertAsync(entity);
        await CurrentUnitOfWork!.SaveChangesAsync();

        return entity.Id;
    }

    [Authorize(OmniAgentPermissions.AgentApp.Default)]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemoteClientServiceName)]
    [DisableAuditing]
    public async Task<ApprovalRequestStatus> GetDecisionForClientAsync(ApprovalDecisionDto input)
    {
        var node = await GetNodeByTokenAsync(input.Token);

        var entity = await _approvalDecisionManager.FindAsync(x => x.ExternalId == input.ExternalId);

        if (entity == null || entity.NodeId != node.Id || entity.AgentId != GetCallerAgentId())
        {
            return ApprovalRequestStatus.Expired;
        }

        return await GetStatusAsync(entity);
    }

    // Null means the caller may decide for every agent; otherwise only for the agents they own.
    private async Task<HashSet<Guid>?> GetRestrictedAgentIdsAsync()
    {
        if (await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Approve))
        {
            return null;
        }

        var userId = CurrentUser.GetId();
        var agents = await _agentRepository.GetListAsync(x => x.UserId == userId);

        return agents.Select(x => x.Id).ToHashSet();
    }

    private async Task<List<ApprovalRequestDto>> GetPendingFileRequestsAsync(HashSet<Guid>? ownedAgentIds)
    {
        var sources = await GetApprovalSourcesAsync(ownedAgentIds);

        if (sources.Count == 0)
        {
            return [];
        }

        var agentNames = await GetAgentNamesAsync(sources);

        return sources
            .SelectMany(
                source => LocalAccessGuard.ListPendingApprovals(source.DirectoryPath)
                    .Select(
                        pending => new ApprovalRequestDto
                        {
                            Id = pending.Id,
                            Action = pending.Action,
                            RequestedAtUtc = pending.RequestedAtUtc,
                            DirectoryPath = pending.DirectoryPath,
                            AgentName = string.Join(", ", source.AgentIds.Select(id => agentNames.GetValueOrDefault(id)).Where(x => !string.IsNullOrEmpty(x))),
                            PluginName = string.Join(", ", source.PluginNames),
                            Source = "file"
                        }
                    )
            )
            .ToList();
    }

    private async Task<List<ApprovalRequestDto>> GetPendingDatabaseRequestsAsync(HashSet<Guid>? ownedAgentIds)
    {
        var now = _clock.Now;

        var requests = await AsyncExecuter.ToListAsync(
            (await _approvalRequestRepository.GetQueryableAsync())
                .AsNoTracking()
                .Where(x => x.Status == ApprovalRequestStatus.Pending && x.ExpiresAtUtc > now)
        );

        if (ownedAgentIds != null)
        {
            requests = requests.Where(x => x.AgentId.HasValue && ownedAgentIds.Contains(x.AgentId.Value)).ToList();
        }

        if (requests.Count == 0)
        {
            return [];
        }

        var agentIds = requests.Where(x => x.AgentId.HasValue).Select(x => x.AgentId!.Value).Distinct().ToList();
        var agents = await _agentRepository.GetListAsync(x => agentIds.Contains(x.Id));
        var agentNames = agents.ToDictionary(x => x.Id, x => x.Name);

        var nodeIds = requests.Where(x => x.NodeId.HasValue).Select(x => x.NodeId!.Value).Distinct().ToList();
        var nodes = await _nodeRepository.GetListAsync(x => nodeIds.Contains(x.Id));
        var nodeNames = nodes.ToDictionary(x => x.Id, x => x.Name);

        return requests
            .Select(
                request => new ApprovalRequestDto
                {
                    Id = request.ExternalId,
                    RequestId = request.Id,
                    Action = request.Action,
                    RequestedAtUtc = request.RequestedAtUtc,
                    DirectoryPath = string.Empty,
                    AgentName = request.AgentId.HasValue ? agentNames.GetValueOrDefault(request.AgentId.Value) : null,
                    PluginName = request.PluginName,
                    NodeName = request.NodeId.HasValue ? nodeNames.GetValueOrDefault(request.NodeId.Value) : null,
                    Source = "database"
                }
            )
            .ToList();
    }

    private async Task DecideDatabaseRequestAsync(Guid requestId, bool approved, HashSet<Guid>? ownedAgentIds)
    {
        var entity = await _approvalDecisionManager.FindAsync(x => x.Id == requestId);

        if (entity == null
            || (ownedAgentIds != null && !(entity.AgentId.HasValue && ownedAgentIds.Contains(entity.AgentId.Value)))
            || !await _approvalDecisionManager.TryDecideAsync(entity, approved, CurrentUser.Id, CurrentUser.UserName))
        {
            throw new UserFriendlyException(L["ApprovalRequestNotFound"]);
        }
    }

    private async Task<ApprovalRequestStatus> GetStatusAsync(ApprovalRequest entity)
    {
        if (entity.Status != ApprovalRequestStatus.Pending || entity.ExpiresAtUtc > _clock.Now)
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
    private async Task<List<ApprovalSource>> GetApprovalSourcesAsync(HashSet<Guid>? ownedAgentIds)
    {
        var plugins = await _agentPluginRepository.GetListAsync();

        var grouped = plugins
            .Select(
                plugin => new
                {
                    plugin.AgentId,
                    plugin.PluginName,
                    RequireApproval = LocalAccessGuard.IsApprovalRequired(plugin.Configuration),
                    ApprovalDirectory = plugin.Configuration.GetValueOrDefaultAs<string>("ApprovalDirectory")?.Trim()
                }
            )
            .Where(x => x.RequireApproval && !string.IsNullOrWhiteSpace(x.ApprovalDirectory))
            .GroupBy(x => Path.GetFullPath(x.ApprovalDirectory!), PathComparer)
            .Select(
                group => new ApprovalSource(
                    group.Key,
                    group.Select(x => x.AgentId).Distinct().ToList(),
                    group.Select(x => x.PluginName).Distinct().ToList()
                )
            )
            .Where(source => ownedAgentIds == null || source.AgentIds.All(ownedAgentIds.Contains))
            .ToList();

        return grouped;
    }

    private async Task<Dictionary<Guid, string>> GetAgentNamesAsync(List<ApprovalSource> sources)
    {
        var agentIds = sources.SelectMany(x => x.AgentIds).Distinct().ToList();

        if (agentIds.Count == 0)
        {
            return [];
        }

        var agents = await _agentRepository.GetListAsync(x => agentIds.Contains(x.Id));

        return agents.ToDictionary(x => x.Id, x => x.Name);
    }

    private static StringComparison PathComparison =>
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private static IEqualityComparer<string> PathComparer =>
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    private static bool PathsEqual(string left, string right) =>
        string.Equals(Path.GetFullPath(left), Path.GetFullPath(right), PathComparison);

    private sealed record ApprovalSource(string DirectoryPath, List<Guid> AgentIds, List<string> PluginNames);
}