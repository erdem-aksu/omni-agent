using System.Threading;
using System.Threading.Tasks;
using OmniAgent.Agents.Execution;

namespace OmniAgent.Agents;

public interface IAutomationExecutionEngine
{
    Task<StepExecutionResult> ExecuteStepAsync(
        AutomationExecutionContext context,
        AutomationStepDto step,
        CancellationToken cancellationToken = default);
}