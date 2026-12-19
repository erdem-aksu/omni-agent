using System;
using System.Threading.Tasks;
using OmniAgent.Agents.ToolPolicies;

namespace OmniAgent.Agents;

public class ToolPolicyAuditor : IToolPolicyAuditor
{
    private readonly IAgentLogAppService _agentLogAppService;

    public ToolPolicyAuditor(IAgentLogAppService agentLogAppService)
    {
        _agentLogAppService = agentLogAppService;
    }

    public async Task RecordAsync(Guid agentId, string message)
    {
        try
        {
            await _agentLogAppService.CreateAgentLogForClientAsync(
                new AgentLogUpsertDto { AgentId = agentId, Message = message });
        }
        catch
        {
            // ignore
        }
    }
}