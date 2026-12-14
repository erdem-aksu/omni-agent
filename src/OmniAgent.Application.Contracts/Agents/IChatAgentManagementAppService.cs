using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace OmniAgent.Agents;

[RemoteService(IsEnabled = false)]
public interface IChatAgentManagementAppService : IApplicationService
{
    Task<List<ManagedAgentSummaryDto>> ListAgentsAsync(Guid userId);

    Task<ManagedAgentSummaryDto> GetAgentAsync(Guid userId, string agentReference);

    Task<Guid> ResolveAgentIdAsync(Guid userId, string agentReference);

    Task<List<ManagedAutomationSummaryDto>> ListAutomationsAsync(Guid userId, string? agentReference);

    Task<List<ManagedLogEntryDto>> GetRecentLogsAsync(Guid userId, string agentReference, int take, bool onlyErrors);

    Task<List<ManagedModelProviderSummaryDto>> ListModelProvidersAsync();
}