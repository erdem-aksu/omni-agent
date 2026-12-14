using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace OmniAgent.Agents;

[RemoteService(IsEnabled = false)]
public interface IAgentTaskAppService : IApplicationService
{
    Task<AgentTaskDto> CreateAsync(CreateAgentTaskDto input);

    Task<AgentTaskDto> GetAsync(Guid taskId, Guid userId);

    Task<List<AgentTaskDto>> GetUndeliveredForAgentAsync(Guid userId, Guid agentId);

    Task<List<AgentTaskDto>> ListBySessionAsync(Guid userId, Guid chatSessionId);

    Task<AgentTaskDto> MarkDeliveredAsync(Guid taskId, Guid userId);

    Task<AgentTaskDto> MarkRunningAsync(Guid taskId, Guid userId);

    Task<AgentTaskDto> CompleteAsync(Guid taskId, Guid userId, bool success, string? result, string? errorMessage);

    Task<AgentTaskDto> CancelAsync(Guid taskId, Guid userId);
}