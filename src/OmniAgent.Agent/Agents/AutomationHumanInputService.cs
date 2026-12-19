using System;
using System.Threading;
using System.Threading.Tasks;
using OmniAgent.Agents.Execution;
using OmniAgent.Agents.Plugins;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

public class AutomationHumanInputService : ITransientDependency
{
    private const string ApprovalPluginName = "Automation";

    private const int TimeoutSeconds = 300;

    private readonly IAgentApprovalGate _approvalGate;
    private readonly AutomationStepPromptBuilder _promptBuilder;

    public AutomationHumanInputService(IAgentApprovalGate approvalGate, AutomationStepPromptBuilder promptBuilder)
    {
        _approvalGate = approvalGate;
        _promptBuilder = promptBuilder;
    }

    public async Task<StepExecutionResult> ExecuteStepAsync(
        AutomationStepDto step,
        AutomationExecutionContext context,
        CancellationToken cancellationToken,
        AutomationStepIteration? iteration = null)
    {
        if (context.IsDryRun)
        {
            return StepExecutionResult.CreateSuccess($"DRY RUN: human input '{step.Name}' requested");
        }

        try
        {
            var answer = await _approvalGate
                .EnsureAnsweredAsync(
                    $"Input needed from automation '{context.Automation.Name}': {_promptBuilder.RenderText(step.Description ?? step.Name, context, iteration)}",
                    ApprovalPluginName,
                    TimeoutSeconds
                )
                .WaitAsync(cancellationToken);

            return string.IsNullOrWhiteSpace(answer)
                ? StepExecutionResult.CreateFailure("The request was approved without an answer.")
                : StepExecutionResult.CreateSuccess(answer);
        }
        catch (ArgumentException ex)
        {
            return StepExecutionResult.CreateFailure(ex.Message);
        }
    }
}