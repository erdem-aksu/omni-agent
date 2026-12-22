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
            EventName = input.EventName,
            TaskText = input.TaskText.Trim(),
            ContextJson = input.ContextJson,
            Status = AgentTaskStatus.Pending,
            Depth = depth
        };

        await _agentTaskRepository.InsertAsync(entity, autoSave: true);

        return await GetDtoAsync(entity.Id);
    }

    public async Task<AgentTaskDto> GetAsync(Guid taskId, Guid userId)
    {
        var entity = await GetOwnedTaskAsync(userId, taskId);

        return await GetDtoAsync(entity.Id);
    }

    public async Task<List<AgentTaskDto>> GetUndeliveredForAgentAsync(Guid userId, Guid agentId)
    {
        await EnsureOwnedAgentAsync(userId, agentId);

        var tasks = (await _agentTaskRepository.GetQueryableAsync())
            .Where(
                x => x.OwnerUserId == userId
                     && x.ToAgentId == agentId
                     && (x.Status == AgentTaskStatus.Pending || x.Status == AgentTaskStatus.Delivered)
            )
            .OrderBy(x => x.CreationTime);

        return await GetDtosAsync(tasks);
    }

    public async Task<List<AgentTaskDto>> ListBySessionAsync(Guid userId, Guid chatSessionId)
    {
        var tasks = (await _agentTaskRepository.GetQueryableAsync())
            .Where(x => x.OwnerUserId == userId && x.ChatSessionId == chatSessionId)
            .OrderByDescending(x => x.CreationTime)
            .Take(50);

        return await GetDtosAsync(tasks);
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

        return await GetDtoAsync(entity.Id);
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

        return await GetDtoAsync(entity.Id);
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

        return await GetDtoAsync(entity.Id);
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

        return await GetDtoAsync(entity.Id);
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

    private async Task<AgentTaskDto> GetDtoAsync(Guid taskId) =>
        (await GetDtosAsync((await _agentTaskRepository.GetQueryableAsync()).Where(x => x.Id == taskId))).Single();

    private async Task<List<AgentTaskDto>> GetDtosAsync(IQueryable<AgentTask> tasks)
    {
        // Keeps tasks of deleted agents: the soft delete filter would drop them in the required agent joins.
        using var softDeleteFilter = DataFilter.Disable<ISoftDelete>();

        return await AsyncExecuter.ToListAsync(AppObjectMapper.ProjectTo<AgentTask, AgentTaskDto>(tasks.Where(x => !x.IsDeleted)));
    }
}