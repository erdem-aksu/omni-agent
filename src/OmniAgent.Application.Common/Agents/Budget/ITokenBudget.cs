using System;
using System.Threading.Tasks;

namespace OmniAgent.Agents.Budget;

public interface ITokenBudget
{
    Task<bool> IsAvailableAsync(Guid agentId);

    Task ReportAsync(Guid agentId, long tokens);
}