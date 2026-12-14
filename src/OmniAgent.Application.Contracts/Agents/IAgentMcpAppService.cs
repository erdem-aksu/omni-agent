using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace OmniAgent.Agents;

public interface IAgentMcpAppService : IApplicationService
{
    Task<AgentMcpAuthUrlDto?> GetMcpAuthUrlAsync(GetMcpAuthUrlRequestDto input);

    Task<AgentMcpServerDto?> RefreshMcpServerTokenAsync(Guid mcpServerId);

    Task<McpServerTestResultDto> TestConnectionAsync(McpServerTestRequestDto input);

    Task<List<McpServerStatusDto>> GetTestStatusesAsync(Guid agentId);
}