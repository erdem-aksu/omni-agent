using System;
using System.Threading;
using System.Threading.Tasks;
using OmniAgent.Agents.Execution;
using OmniAgent.Agents.Plugins;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

public class AutomationEscalationService : ITransientDependency
{
    private const string ApprovalPluginName = "Automation";

    private const int TimeoutSeconds = 300;

    private readonly IAgentApprovalGate _approvalGate;
    private readonly AutomationStepPromptBuilder _promptBuilder;

    public AutomationEscalationService(IAgentApprovalGate approvalGate, AutomationStepPromptBuilder promptBuilder)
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
            return StepExecutionResult.CreateSuccess($"DRY RUN: escalation '{step.Name}' sent");
        }

        try
        {
            await RequestAsync(context.Automation, _promptBuilder.RenderText(step.Description ?? step.Name, context, iteration))
                .WaitAsync(cancellationToken);

            return StepExecutionResult.CreateSuccess("The owner acknowledged the escalation.");
        }
        catch (ArgumentException ex)
        {
            return StepExecutionResult.CreateFailure(ex.Message);
        }
    }

    // The decision does not matter here, so the caller never waits for the approver.
    public void Notify(AutomationDto automation, string reason) =>
        _ = Task.Run(
            async () =>
            {
                try
                {
                    await RequestAsync(automation, reason);
                }
                catch
                {
                    // ignore
                }
            }
        );

    private Task RequestAsync(AutomationDto automation, string message) =>
        _approvalGate.EnsureApprovedAsync($"Escalation from automation '{automation.Name}': {message}", ApprovalPluginName, TimeoutSeconds);
}