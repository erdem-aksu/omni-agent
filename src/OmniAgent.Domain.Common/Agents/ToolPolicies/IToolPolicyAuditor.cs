using System;
using System.Threading.Tasks;

namespace OmniAgent.Agents.ToolPolicies;

public interface IToolPolicyAuditor
{
    Task RecordAsync(Guid agentId, string message);
}