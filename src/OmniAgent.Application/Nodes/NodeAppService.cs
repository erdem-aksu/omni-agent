using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Docker.DotNet.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Logging;
using OmniAgent.Agents;
using OmniAgent.Agents.Jobs;
using OmniAgent.Data;
using OmniAgent.Permissions;
using Volo.Abp;
using Volo.Abp.Auditing;
using Volo.Abp.Data;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Security.Encryption;
using Volo.Abp.Timing;

namespace OmniAgent.Nodes;

public class NodeAppService : OmniAgentAppService, INodeAppService
{
    private readonly IRepository<Node, Guid> _nodeRepository;
    private readonly IStringEncryptionService _stringEncryptionService;
    private readonly IClock _clock;
    private readonly IRepository<NodeRegistrationToken, Guid> _registrationTokenRepository;
    private readonly NodeTokenResolver _nodeTokenResolver;
    private readonly IRepository<Agent, Guid> _agentRepository;

    public NodeAppService(
        IRepository<Node, Guid> serverRepository,
        IStringEncryptionService stringEncryptionService,
        IClock clock,
        IRepository<NodeRegistrationToken, Guid> registrationTokenRepository,
        NodeTokenResolver nodeTokenResolver,
        IRepository<Agent, Guid> agentRepository)
    {
        _agentRepository = agentRepository;
        _nodeRepository = serverRepository;
        _stringEncryptionService = stringEncryptionService;
        _clock = clock;
        _registrationTokenRepository = registrationTokenRepository;
        _nodeTokenResolver = nodeTokenResolver;
    }

    [Authorize(OmniAgentPermissions.Nodes.Default)]
    public async Task<NodePagedListDto> GetPagedListAsync(NodeListRequestDto input)
    {
        var onlineSince = _clock.Now.AddSeconds(-NodeConsts.OnlineThresholdSeconds);
        var search = input.Search?.Trim().ToLowerInvariant();

        input.OrderBy ??= nameof(NodeListDto.Name);

        var query = (await _nodeRepository.GetQueryableAsync())
            .WhereIf(!string.IsNullOrEmpty(search), x => x.Name.ToLower().Contains(search!))
            .WhereIf(input.Kind.HasValue, x => x.Kind == input.Kind)
            .WhereIf(!string.IsNullOrWhiteSpace(input.Tag), x => x.Tags.Contains(input.Tag!));

        var statusCounts = (await AsyncExecuter.ToListAsync(
            query
                .GroupBy(
                    x => x.IsDisabled
                        ? NodeStatusFilter.Disabled
                        : x.OfflineSinceUtc == null && x.LastHeartbeatAtUtc >= onlineSince
                            ? NodeStatusFilter.Online
                            : NodeStatusFilter.Offline
                )
                .Select(g => new { Status = g.Key, Count = g.Count() })
        )).ToDictionary(x => x.Status, x => x.Count);

        var page = await query
            .WhereIf(
                input.Status == NodeStatusFilter.Online,
                x => !x.IsDisabled && x.OfflineSinceUtc == null && x.LastHeartbeatAtUtc >= onlineSince
            )
            .WhereIf(
                input.Status == NodeStatusFilter.Offline,
                x => !x.IsDisabled && (x.OfflineSinceUtc != null || x.LastHeartbeatAtUtc == null || x.LastHeartbeatAtUtc < onlineSince)
            )
            .WhereIf(input.Status == NodeStatusFilter.Disabled, x => x.IsDisabled)
            .ToPagedListAsync<NodeListDto>(input, AsyncExecuter, AppObjectMapper);

        return new NodePagedListDto(page)
        {
            OnlineCount = statusCounts.GetValueOrDefault(NodeStatusFilter.Online),
            OfflineCount = statusCounts.GetValueOrDefault(NodeStatusFilter.Offline),
            DisabledCount = statusCounts.GetValueOrDefault(NodeStatusFilter.Disabled)
        };
    }

    [Authorize(OmniAgentPermissions.Nodes.Default)]
    public async Task<GridPagedResultDto<NameValueDto>> GetTagSelectListAsync(GridPagedResultRequestDto input)
    {
        var tags = (await _nodeRepository.GetQueryableAsync())
            .SelectMany(x => x.Tags)
            .Distinct()
            .OrderBy(x => x)
            .Select(x => new NameValueDto { Name = x, Value = x });

        return await tags.ToPagedResultAsync(input, AsyncExecuter);
    }

    [Authorize(OmniAgentPermissions.Nodes.Default)]
    public async Task<NodeDto> GetAsync(Guid id)
    {
        return ObjectMapper.Map<Node, NodeDto>(await _nodeRepository.GetAsync(id));
    }

    [Authorize(OmniAgentPermissions.Nodes.Default)]
    public async Task<NodeStatusDto> GetStatusAsync(Guid id, NodeStatusRequestDto input)
    {
        var node = await _nodeRepository.GetAsync(id);
        var nodeAgents = (await _agentRepository.GetQueryableAsync()).Where(x => x.NodeId == id);

        var counts = (await AsyncExecuter.ToListAsync(
                nodeAgents.GroupBy(x => x.Status).Select(g => new { Status = g.Key, Count = g.Count() })
            ))
            .ToDictionary(x => x.Status, x => x.Count);

        var search = input.Search?.Trim().ToLowerInvariant();
        var filtered = nodeAgents
            .WhereIf(!string.IsNullOrEmpty(search), x => x.Name.ToLower().Contains(search!))
            .WhereIf(input.Status.HasValue, x => x.Status == input.Status);

        var totalCount = await AsyncExecuter.CountAsync(filtered);
        var agents = await AsyncExecuter.ToListAsync(
            filtered
                .OrderBy(x => x.Name)
                .Skip(input.PageIndex * input.PageSize)
                .Take(input.PageSize)
                .Select(x => new NodeStatusAgentDto { Id = x.Id, Name = x.Name, Status = x.Status })
        );

        if (node.Kind == NodeKind.Docker && agents.Count > 0)
        {
            var containerStates = await GetContainerStatesAsync(node);

            foreach (var agent in agents)
            {
                agent.ContainerState = containerStates == null
                    ? "unknown"
                    : containerStates.GetValueOrDefault($"omni-agent-{agent.Id}", "missing");
            }
        }

        return new NodeStatusDto
        {
            Id = node.Id,
            Name = node.Name,
            Kind = node.Kind,
            Host = node.Host,
            IsDisabled = node.IsDisabled,
            IsOnline = !node.IsDisabled
                       && node.OfflineSinceUtc == null
                       && node.LastHeartbeatAtUtc >= _clock.Now.AddSeconds(-NodeConsts.OnlineThresholdSeconds),
            LastHeartbeatAtUtc = node.LastHeartbeatAtUtc,
            Capabilities = ParseCapabilities(node.Capabilities),
            AgentCount = counts.Values.Sum(),
            RunningCount = counts.GetValueOrDefault(AgentStatus.Running),
            StoppedCount = counts.GetValueOrDefault(AgentStatus.Stopped),
            ErrorCount = counts.GetValueOrDefault(AgentStatus.Error),
            TotalCount = totalCount,
            Agents = agents
        };
    }

    [Authorize(OmniAgentPermissions.Nodes.Default)]
    public async Task<GridPagedResultDto<NameValueDto<Guid>>> GetSelectListAsync(GridPagedResultRequestDto input)
    {
        return await _nodeRepository.ToPagedResultAsync<Node, NameValueDto<Guid>>(input, AppObjectMapper);
    }

    [Authorize(OmniAgentPermissions.Nodes.Upsert)]
    public async Task<NodeDto> UpsertAsync(NodeUpsertDto input)
    {
        var entity = input.Id.HasValue
            ? await _nodeRepository.GetAsync(input.Id.Value)
            : new Node();

        entity.SetConcurrencyStampIfNotNull(input.ConcurrencyStamp);

        ObjectMapper.Map(input, entity);

        entity.Tags = NodeTags.Normalize(input.Tags);

        if (entity.IsEnrolled)
        {
            entity.Kind = NodeKind.LocalWorker;
        }

        if (!string.IsNullOrEmpty(input.Config))
        {
            entity.Config = _stringEncryptionService.Encrypt(input.Config)!;
        }

        if (!string.IsNullOrEmpty(input.RegistryPassword))
        {
            entity.RegistryPassword = _stringEncryptionService.Encrypt(input.RegistryPassword);
        }

        if (input.Id.HasValue)
        {
            await _nodeRepository.UpdateAsync(entity);
        }
        else
        {
            await _nodeRepository.InsertAsync(entity);
        }

        await CurrentUnitOfWork!.SaveChangesAsync();

        return ObjectMapper.Map<Node, NodeDto>(entity);
    }

    [Authorize(OmniAgentPermissions.Nodes.Delete)]
    public async Task DeleteAsync(Guid id)
    {
        await _nodeRepository.DeleteAsync(id);
    }

    [Authorize(OmniAgentPermissions.Nodes.Upsert)]
    public async Task<string> RegenerateTokenAsync(Guid id)
    {
        var entity = await _nodeRepository.GetAsync(id);

        if (entity.IsDisabled)
        {
            throw new UserFriendlyException(L["NodeDisabledError", entity.Name]);
        }

        var token = IssueToken(entity);

        await _nodeRepository.UpdateAsync(entity);
        await CurrentUnitOfWork!.SaveChangesAsync();

        return token;
    }

    [Authorize(OmniAgentPermissions.Nodes.Upsert)]
    [DisableAuditing]
    public async Task<NodeRegistrationTokenDto> CreateRegistrationTokenAsync(int lifetimeHours = NodeConsts.DefaultRegistrationTokenLifetimeHours)
    {
        var now = _clock.Now;
        var token = NodeTokens.Generate();
        var entity = new NodeRegistrationToken(GuidGenerator.Create())
        {
            TokenHash = NodeTokens.Hash(token),
            ExpiresAtUtc = now.AddHours(Math.Clamp(lifetimeHours, 1, NodeConsts.MaxRegistrationTokenLifetimeHours))
        };

        await _registrationTokenRepository.DeleteAsync(x => x.UsedAtUtc == null && x.ExpiresAtUtc <= now);
        await _registrationTokenRepository.InsertAsync(entity);
        await CurrentUnitOfWork!.SaveChangesAsync();

        return new NodeRegistrationTokenDto { Token = token, ExpiresAtUtc = entity.ExpiresAtUtc };
    }

    [Authorize(OmniAgentPermissions.Nodes.Upsert)]
    public async Task SetDisabledAsync(Guid id, bool isDisabled)
    {
        using var disableConcurrency = DataFilter.Disable<IHasConcurrencyStamp>();

        var entity = await _nodeRepository.GetAsync(id);

        entity.IsDisabled = isDisabled;

        if (isDisabled)
        {
            entity.Token = null;
            entity.TokenHash = null;
        }
        else
        {
            entity.OfflineSinceUtc = null;
            entity.LastHeartbeatAtUtc = null;
        }

        await _nodeRepository.UpdateAsync(entity);
        await CurrentUnitOfWork!.SaveChangesAsync();
    }

    [Authorize(OmniAgentPermissions.AgentApp.Default)]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemoteClientServiceName)]
    [DisableAuditing]
    public async Task<NodeEnrollResultDto> EnrollAsync(NodeEnrollDto input)
    {
        if (string.IsNullOrWhiteSpace(input.RegistrationToken))
        {
            throw new UserFriendlyException(L["NodeRegistrationTokenInvalid"]);
        }

        var now = _clock.Now;
        var tokenHash = NodeTokens.Hash(input.RegistrationToken);
        var registration = await _registrationTokenRepository.FindAsync(
                               x => x.TokenHash == tokenHash && x.UsedAtUtc == null && x.ExpiresAtUtc > now
                           )
                           ?? throw new UserFriendlyException(L["NodeRegistrationTokenInvalid"]);

        var name = input.Name?.Trim();

        if (string.IsNullOrEmpty(name))
        {
            throw new UserFriendlyException(L["NodeNameRequired"]);
        }

        var node = new Node(GuidGenerator.Create())
        {
            Name = name[..Math.Min(name.Length, NodeConsts.MaxNameLength)],
            Kind = NodeKind.LocalWorker,
            IsEnrolled = true
        };
        var token = IssueToken(node);

        // The concurrency stamp makes a second, parallel use of the same registration token fail.
        registration.UsedAtUtc = now;
        registration.NodeId = node.Id;
        await _registrationTokenRepository.UpdateAsync(registration);
        await _nodeRepository.InsertAsync(node);
        await CurrentUnitOfWork!.SaveChangesAsync();

        return new NodeEnrollResultDto { NodeId = node.Id, NodeName = node.Name, Token = token };
    }

    [Authorize(OmniAgentPermissions.AgentApp.Default)]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemoteClientServiceName)]
    [DisableAuditing]
    public async Task<NodeInfoDto> RegisterNodeAsync(NodeRegisterDto input)
    {
        using var disableConcurrency = DataFilter.Disable<IHasConcurrencyStamp>();

        var entity = await GetByTokenAsync(input.Token);

        entity.LastHeartbeatAtUtc = _clock.Now;
        entity.OfflineSinceUtc = null;
        entity.Version = input.Version;
        entity.Capabilities = JsonSerializer.Serialize(NodeTags.Normalize(input.Capabilities));

        // Only changed columns are saved, so a concurrent disable is never overwritten.
        await CurrentUnitOfWork!.SaveChangesAsync();

        return MapToNodeInfo(entity);
    }

    [Authorize(OmniAgentPermissions.AgentApp.Default)]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemoteClientServiceName)]
    [DisableAuditing]
    public async Task<NodeInfoDto> HeartbeatAsync(NodeHeartbeatDto input)
    {
        using var disableConcurrency = DataFilter.Disable<IHasConcurrencyStamp>();

        var entity = await GetByTokenAsync(input.Token);

        entity.LastHeartbeatAtUtc = _clock.Now;
        entity.OfflineSinceUtc = null;

        if (!string.IsNullOrWhiteSpace(input.Version))
        {
            entity.Version = input.Version;
        }

        await CurrentUnitOfWork!.SaveChangesAsync();

        return MapToNodeInfo(entity);
    }

    private async Task<Dictionary<string, string>?> GetContainerStatesAsync(Node node)
    {
        try
        {
            using var dockerClient = NodeDockerClientFactory.CreateClient(node, _stringEncryptionService);
            using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(5));

            var containers = await dockerClient.Containers.ListContainersAsync(
                new ContainersListParameters
                {
                    All = true,
                    Filters = new Dictionary<string, IDictionary<string, bool>>
                    {
                        ["name"] = new Dictionary<string, bool> { ["omni-agent-"] = true }
                    }
                },
                cancellation.Token
            );

            return containers
                .SelectMany(x => x.Names.Select(name => (Name: name.TrimStart('/'), x.State)))
                .ToDictionary(x => x.Name, x => x.State);
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "Could not read the container states of node {NodeId}", node.Id);

            return null;
        }
    }

    private static List<string> ParseCapabilities(string? capabilities)
    {
        if (string.IsNullOrWhiteSpace(capabilities))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<string>>(capabilities) ?? [];
        }
        catch (JsonException)
        {
            return [capabilities];
        }
    }

    private string IssueToken(Node entity)
    {
        var token = NodeTokens.Generate();

        entity.Token = _stringEncryptionService.Encrypt(token);
        entity.TokenHash = NodeTokens.Hash(token);

        return token;
    }

    private async Task<Node> GetByTokenAsync(string? token) =>
        await _nodeTokenResolver.FindByTokenAsync(token)
        ?? throw new UserFriendlyException(L["NodeTokenInvalid"]);

    private static NodeInfoDto MapToNodeInfo(Node entity) =>
        new()
        {
            NodeId = entity.Id,
            NodeName = entity.Name,
            Kind = entity.Kind
        };
}