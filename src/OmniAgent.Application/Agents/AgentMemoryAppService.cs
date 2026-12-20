using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using OmniAgent.Nodes;
using OmniAgent.Permissions;
using Volo.Abp;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Uow;

namespace OmniAgent.Agents;

public class AgentMemoryAppService : OmniAgentAppService, IAgentMemoryAppService
{
    private readonly IRepository<AgentMemory, Guid> _memoryRepository;
    private readonly IRepository<Agent, Guid> _agentRepository;
    private readonly NodeTokenResolver _nodeTokenResolver;

    public AgentMemoryAppService(
        IRepository<AgentMemory, Guid> memoryRepository,
        IRepository<Agent, Guid> agentRepository,
        NodeTokenResolver nodeTokenResolver)
    {
        _memoryRepository = memoryRepository;
        _agentRepository = agentRepository;
        _nodeTokenResolver = nodeTokenResolver;
    }

    [Authorize(OmniAgentPermissions.AgentApp.Default)]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemoteClientServiceName)]
    [DisableAuditing]
    public async Task<List<AgentMemoryDto>> GetAllForClientAsync(AgentMemoryClientRequestDto input)
    {
        await CheckNodeAgentAsync(input.Token, input.AgentId);

        return await AsyncExecuter.ToListAsync(
            (await _memoryRepository.GetQueryableAsync())
            .Where(x => x.AgentId == input.AgentId)
            .OrderByDescending(x => x.LastModificationTime ?? x.CreationTime)
            .Select(
                x => new AgentMemoryDto
                {
                    Key = x.Key,
                    Value = x.Value,
                    UpdatedAtUtc = x.LastModificationTime ?? x.CreationTime
                }
            )
        );
    }

    [Authorize(OmniAgentPermissions.AgentApp.Default)]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemoteClientServiceName)]
    [DisableAuditing]
    public async Task SaveForClientAsync(AgentMemorySaveForClientDto input)
    {
        await CheckNodeAgentAsync(input.Token, input.AgentId);

        var key = input.Key.Trim();

        if (key.Length is 0 or > AgentMemoryLimits.MaxKeyLength || input.Value.Length > AgentMemoryLimits.MaxValueLength)
        {
            throw new UserFriendlyException(L["AgentMemoryInvalid"]);
        }

        var query = await _memoryRepository.GetQueryableAsync();
        var existing = await AsyncExecuter.FirstOrDefaultAsync(query.Where(x => x.AgentId == input.AgentId && x.Key == key));

        if (existing != null)
        {
            existing.Value = input.Value;
            await _memoryRepository.UpdateAsync(existing, autoSave: true);
            return;
        }

        try
        {
            using var unitOfWork = UnitOfWorkManager.Begin(requiresNew: true);

            if (await _memoryRepository.CountAsync(x => x.AgentId == input.AgentId) >= AgentMemoryLimits.MaxEntriesPerAgent)
            {
                var oldest = await AsyncExecuter.FirstOrDefaultAsync(
                    (await _memoryRepository.GetQueryableAsync())
                    .Where(x => x.AgentId == input.AgentId)
                    .OrderBy(x => x.LastModificationTime ?? x.CreationTime)
                );

                if (oldest != null)
                {
                    await _memoryRepository.DeleteAsync(oldest, autoSave: true);
                }
            }

            await _memoryRepository.InsertAsync(
                new AgentMemory(GuidGenerator.Create()) { AgentId = input.AgentId, Key = key, Value = input.Value },
                autoSave: true
            );

            await unitOfWork.CompleteAsync();
        }
        catch (Exception)
        {
            using var unitOfWork = UnitOfWorkManager.Begin(requiresNew: true);

            var raced = await AsyncExecuter.FirstOrDefaultAsync(
                (await _memoryRepository.GetQueryableAsync()).Where(x => x.AgentId == input.AgentId && x.Key == key)
            );

            if (raced == null)
            {
                throw;
            }

            raced.Value = input.Value;
            await _memoryRepository.UpdateAsync(raced, autoSave: true);

            await unitOfWork.CompleteAsync();
        }
    }

    [Authorize(OmniAgentPermissions.AgentApp.Default)]
    [RemoteService(Name = OmniAgentRemoteServiceConsts.RemoteClientServiceName)]
    [DisableAuditing]
    public async Task DeleteForClientAsync(AgentMemoryClientRequestDto input)
    {
        await CheckNodeAgentAsync(input.Token, input.AgentId);

        if (string.IsNullOrWhiteSpace(input.Key))
        {
            return;
        }

        await _memoryRepository.DeleteAsync(x => x.AgentId == input.AgentId && x.Key == input.Key.Trim(), autoSave: true);
    }

    private async Task CheckNodeAgentAsync(string token, Guid agentId)
    {
        CheckCallerAgent(agentId);

        var node = await _nodeTokenResolver.FindByTokenAsync(token) ?? throw new UserFriendlyException(L["NodeTokenInvalid"]);

        if (!await _agentRepository.AnyAsync(x => x.Id == agentId && x.NodeId == node.Id))
        {
            throw new UserFriendlyException(L["NodeTokenInvalid"]);
        }
    }
}