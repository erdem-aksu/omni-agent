using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;

namespace OmniAgent.Agents;

public class AgentTaskAppService : OmniAgentAppService, IAgentTaskAppService
{
    private readonly IRepository<AgentTask, Guid> _agentTaskRepository;
    private readonly IRepository<Agent, Guid> _agentRepository;

    public AgentTaskAppService(
        IRepository<AgentTask, Guid> agentTaskRepository,
        IRepository<Agent, Guid> agentRepository)
    {
        _agentTaskRepository = agentTaskRepository;
        _agentRepository = agentRepository;
    }

    public async Task<AgentTaskDto> CreateAsync(CreateAgentTaskDto input)
    {
        if (input.FromAgentId == input.ToAgentId)
        {
            throw new UserFriendlyException(L["AgentTaskSelfDelegationNotAllowed"]);
        }

        if (string.IsNullOrWhiteSpace(input.TaskText))
        {
            throw new UserFriendlyException(L["Validation:Required", L["AgentTask"]]);
        }

        await EnsureOwnedAgentAsync(input.OwnerUserId, input.FromAgentId);
        await EnsureOwnedAgentAsync(input.OwnerUserId, input.ToAgentId);

        var depth = await ResolveDepthAsync(input);

        if (depth > AgentDelegationLimits.MaxDepth)
        {
            throw new UserFriendlyException(L["AgentTaskMaxDepthExceeded", AgentDelegationLimits.MaxDepth]);
        }

        var entity = new AgentTask(GuidGenerator.Create())
        {
            OwnerUserId = input.OwnerUserId,
            FromAgentId = input.FromAgentId,
            ToAgentId = input.ToAgentId,
            ChatSessionId = input.ChatSessionId,
            ParentTaskId = input.ParentTaskId,
            CorrelationId = input.CorrelationId == Guid.Empty ? GuidGenerator.Create() : input.CorrelationId,
            TaskText = input.TaskText.Trim(),
            ContextJson = input.ContextJson,
            Status = AgentTaskStatus.Pending,
            Depth = depth
        };

        await _agentTaskRepository.InsertAsync(entity, autoSave: true);

        return await MapToDtoAsync(entity);
    }

    public async Task<AgentTaskDto> GetAsync(Guid taskId, Guid userId)
    {
        var entity = await GetOwnedTaskAsync(userId, taskId);

        return await MapToDtoAsync(entity);
    }

    public async Task<List<AgentTaskDto>> GetUndeliveredForAgentAsync(Guid userId, Guid agentId)
    {
        await EnsureOwnedAgentAsync(userId, agentId);

        var tasks = await _agentTaskRepository.GetListAsync(
            x => x.OwnerUserId == userId
                && x.ToAgentId == agentId
                && (x.Status == AgentTaskStatus.Pending || x.Status == AgentTaskStatus.Delivered));

        var result = new List<AgentTaskDto>();

        foreach (var task in tasks.OrderBy(x => x.CreationTime))
        {
            result.Add(await MapToDtoAsync(task));
        }

        return result;
    }

    public async Task<List<AgentTaskDto>> ListBySessionAsync(Guid userId, Guid chatSessionId)
    {
        var tasks = await _agentTaskRepository.GetListAsync(
            x => x.OwnerUserId == userId && x.ChatSessionId == chatSessionId);

        var result = new List<AgentTaskDto>();

        foreach (var task in tasks.OrderByDescending(x => x.CreationTime).Take(50))
        {
            result.Add(await MapToDtoAsync(task));
        }

        return result;
    }

    public async Task<AgentTaskDto> MarkDeliveredAsync(Guid taskId, Guid userId)
    {
        var entity = await GetOwnedTaskAsync(userId, taskId);

        if (entity.Status == AgentTaskStatus.Pending)
        {
            entity.Status = AgentTaskStatus.Delivered;
            entity.DeliveredAt = DateTime.UtcNow;
            await _agentTaskRepository.UpdateAsync(entity, autoSave: true);
        }

        return await MapToDtoAsync(entity);
    }

    public async Task<AgentTaskDto> MarkRunningAsync(Guid taskId, Guid userId)
    {
        var entity = await GetOwnedTaskAsync(userId, taskId);

        if (entity.Status is AgentTaskStatus.Pending or AgentTaskStatus.Delivered)
        {
            entity.Status = AgentTaskStatus.Running;
            entity.DeliveredAt ??= DateTime.UtcNow;
            await _agentTaskRepository.UpdateAsync(entity, autoSave: true);
        }

        return await MapToDtoAsync(entity);
    }

    public async Task<AgentTaskDto> CompleteAsync(Guid taskId, Guid userId, bool success, string? result, string? errorMessage)
    {
        var entity = await GetOwnedTaskAsync(userId, taskId);

        if (entity.Status is not (AgentTaskStatus.Completed or AgentTaskStatus.Failed or AgentTaskStatus.Cancelled))
        {
            entity.Status = success ? AgentTaskStatus.Completed : AgentTaskStatus.Failed;
            entity.Result = result;
            entity.ErrorMessage = errorMessage;
            entity.CompletedAt = DateTime.UtcNow;
            await _agentTaskRepository.UpdateAsync(entity, autoSave: true);
        }

        return await MapToDtoAsync(entity);
    }

    public async Task<AgentTaskDto> CancelAsync(Guid taskId, Guid userId)
    {
        var entity = await GetOwnedTaskAsync(userId, taskId);

        if (entity.Status is AgentTaskStatus.Pending or AgentTaskStatus.Delivered or AgentTaskStatus.Running)
        {
            entity.Status = AgentTaskStatus.Cancelled;
            entity.CompletedAt = DateTime.UtcNow;
            await _agentTaskRepository.UpdateAsync(entity, autoSave: true);
        }

        return await MapToDtoAsync(entity);
    }

    private async Task<int> ResolveDepthAsync(CreateAgentTaskDto input)
    {
        if (!input.ParentTaskId.HasValue)
        {
            return 1;
        }

        var parent = await _agentTaskRepository.FindAsync(
            x => x.Id == input.ParentTaskId.Value
                 && x.OwnerUserId == input.OwnerUserId
                 && x.ToAgentId == input.FromAgentId
        ) ?? throw new UserFriendlyException(L["AgentTaskInvalidParent"]);

        return parent.Depth + 1;
    }

    private async Task<AgentTask> GetOwnedTaskAsync(Guid userId, Guid taskId) =>
        await _agentTaskRepository.GetAsync(x => x.Id == taskId && x.OwnerUserId == userId);

    private async Task<Agent> EnsureOwnedAgentAsync(Guid userId, Guid agentId) =>
        await _agentRepository.GetAsync(x => x.Id == agentId && x.UserId == userId);

    private async Task<AgentTaskDto> MapToDtoAsync(AgentTask entity)
    {
        var agentIds = new[] { entity.FromAgentId, entity.ToAgentId }.Distinct().ToList();
        var agents = await _agentRepository.GetListAsync(x => agentIds.Contains(x.Id));
        var names = agents.ToDictionary(x => x.Id, x => x.Name);

        return new AgentTaskDto
        {
            Id = entity.Id,
            OwnerUserId = entity.OwnerUserId,
            FromAgentId = entity.FromAgentId,
            FromAgentName = names.GetValueOrDefault(entity.FromAgentId),
            ToAgentId = entity.ToAgentId,
            ToAgentName = names.GetValueOrDefault(entity.ToAgentId),
            ChatSessionId = entity.ChatSessionId,
            ParentTaskId = entity.ParentTaskId,
            CorrelationId = entity.CorrelationId,
            TaskText = entity.TaskText,
            ContextJson = entity.ContextJson,
            Status = entity.Status,
            Result = entity.Result,
            ErrorMessage = entity.ErrorMessage,
            Depth = entity.Depth,
            DeliveredAt = entity.DeliveredAt,
            CompletedAt = entity.CompletedAt,
            CreationTime = entity.CreationTime,
            CreatorId = entity.CreatorId,
            LastModificationTime = entity.LastModificationTime,
            LastModifierId = entity.LastModifierId,
            IsDeleted = entity.IsDeleted,
            DeleterId = entity.DeleterId,
            DeletionTime = entity.DeletionTime
        };
    }
}