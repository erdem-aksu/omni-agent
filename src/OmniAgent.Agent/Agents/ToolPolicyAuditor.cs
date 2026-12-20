using System;
using System.Threading.Tasks;
using OmniAgent.Agents.ToolPolicies;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

public class ToolPolicyAuditor : IToolPolicyAuditor, ITransientDependency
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