using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using OmniAgent.Data;
using OmniAgent.Permissions;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.ObjectExtending;
using Volo.Abp.Users;

namespace OmniAgent.Agents;

public class AgentLogAppService : OmniAgentAppService, IAgentLogAppService
{
    private readonly IRepository<AgentLog, Guid> _agentLogRepository;
    private readonly IRepository<Agent, Guid> _agentRepository;

    public AgentLogAppService(
        IRepository<AgentLog, Guid> agentLogRepository,
        IRepository<Agent, Guid> agentRepository)
    {
        _agentLogRepository = agentLogRepository;
        _agentRepository = agentRepository;
    }

    [Authorize]
    public async Task<GridPagedResultDto<AgentLogDto>> GetLogsGridPagedListAsync(Guid agentId, GridPagedResultRequestDto input)
    {
        var canViewAll = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Default);
        var canViewAllAudit = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.ViewAllAudit);
        var userId = CurrentUser.GetId();

        return await _agentLogRepository.ToMappedPagedResultAsync(
            input,
            entity => ObjectMapper.Map<AgentLog, AgentLogDto>(entity),
            q => q.Where(
                x => x.AgentId == agentId && (canViewAll || x.Agent.UserId == userId) &&
                     (canViewAllAudit || x.Agent.UserId == userId || !x.Message.StartsWith(AgentLogAuditPrefix.Value))
            )
        );
    }

    [Authorize]
    public async Task<GridPagedResultDto<AgentAuditLogDto>> GetAuditLogsPagedListAsync(AgentAuditLogRequestDto input)
    {
        var canViewAll = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.ViewAllAudit);
        var userId = CurrentUser.GetId();
        var text = input.Text?.Trim().ToLowerInvariant();

        var query = (await _agentLogRepository.GetQueryableAsync())
            .Where(x => x.Message.StartsWith(AgentLogAuditPrefix.Value))
            .WhereIf(!canViewAll, x => x.Agent.UserId == userId)
            .WhereIf(input.AgentId.HasValue, x => x.AgentId == input.AgentId)
            .WhereIf(!string.IsNullOrEmpty(text), x => x.Message.ToLower().Contains(text!))
            .WhereIf(input.StartTime.HasValue, x => x.CreationTime >= input.StartTime)
            .WhereIf(input.EndTime.HasValue, x => x.CreationTime < input.EndTime);

        var total = await AsyncExecuter.CountAsync(query);

        var data = await AsyncExecuter.ToListAsync(
            query
                .OrderByDescending(x => x.CreationTime)
                .ThenByDescending(x => x.Id)
                .Skip(Math.Max(input.Skip ?? 0, 0))
                .Take(Math.Clamp(input.Top ?? PagedResultExtensions.DefaultMaxResultCount, 1, PagedResultExtensions.MaxResultCount))
                .Select(
                    x => new AgentAuditLogDto
                    {
                        Id = x.Id,
                        CreationTime = x.CreationTime,
                        AgentId = x.AgentId,
                        AgentName = x.Agent.Name,
                        Message = x.Message
                    }
                )
        );

        return new GridPagedResultDto<AgentAuditLogDto>
        {
            Data = data,
            Total = total
        };
    }

    [Authorize]
    public async Task<List<AgentAuditLogAgentDto>> GetAuditLogAgentsAsync()
    {
        var canViewAll = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.ViewAllAudit);
        var userId = CurrentUser.GetId();

        var query = (await _agentRepository.GetQueryableAsync())
            .WhereIf(!canViewAll, x => x.UserId == userId)
            .OrderBy(x => x.Name)
            .Select(
                x => new AgentAuditLogAgentDto
                {
                    Id = x.Id,
                    Name = x.Name
                }
            );

        return await AsyncExecuter.ToListAsync(query);
    }

    [Authorize]
    [RemoteService(AllowedNames = [OmniAgentRemoteServiceConsts.RemoteServiceName, OmniAgentRemoteServiceConsts.RemotePublicServiceName])]
    public async Task CleanAgentLogsAsync(Guid id)
    {
        var hasPermission = await AuthorizationService.IsGrantedAsync(OmniAgentPermissions.Agents.Upsert);
        var userId = CurrentUser.GetId();

        await _agentLogRepository.DeleteDirectAsync(
            x => x.AgentId == id && (hasPermission || x.Agent.UserId == userId) &&
                 !x.Message.StartsWith(AgentLogAuditPrefix.Value)
        );
    }

    [Authorize(OmniAgentPermissions.AgentApp.Default)]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemoteClientServiceName)]
    [DisableAuditing]
    public async Task CreateAgentLogForClientAsync(AgentLogUpsertDto input)
    {
        var entity = ObjectMapper.Map<AgentLogUpsertDto, AgentLog>(input);

        input.MapExtraPropertiesTo(entity);

        entity.AgentId = GetCallerAgentId();

        await _agentLogRepository.InsertAsync(entity);
    }
}