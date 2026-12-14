using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace OmniAgent.Agents.Planning;

public interface IAutomationPlanningService
{
    Task<List<AutomationStepDto>> GenerateStepsAsync(
        string automationDescription,
        AutomationType automationType,
        StepExecutionMode stepExecutionMode,
        string? triggerEventName,
        AgentDto agent,
        Dictionary<string, object?>? context = null,
        CancellationToken cancellationToken = default);
}