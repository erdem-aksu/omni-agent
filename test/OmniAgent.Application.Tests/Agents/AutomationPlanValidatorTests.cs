using System.Collections.Generic;
using System.Collections.ObjectModel;
using Microsoft.SemanticKernel;
using OmniAgent.Agents.Planning;
using OmniAgent.Agents.Plugins;
using OmniAgent.SemanticKernel;
using Shouldly;
using Volo.Abp;
using Xunit;

namespace OmniAgent.Agents;

public class AutomationPlanValidatorTests
{
    [Fact]
    public void Unknown_action_should_be_rejected()
    {
        var kernel = CreateKernel(requiresApprovalByDefault: false, approvalConfigured: false);

        Should.Throw<UserFriendlyException>(
            () => AutomationPlanValidator.Validate(kernel, [CreateStep("Local-Missing", AutomationStepExecutionType.Direct)])
        );
    }

    [Fact]
    public void Unknown_action_should_be_rejected_for_ai_assisted_steps_too()
    {
        var kernel = CreateKernel(requiresApprovalByDefault: false, approvalConfigured: false);

        Should.Throw<UserFriendlyException>(
            () => AutomationPlanValidator.Validate(kernel, [CreateStep("Missing", AutomationStepExecutionType.AIAssisted)])
        );
    }

    [Fact]
    public void Direct_step_without_action_should_be_rejected_but_ai_assisted_may_omit_it()
    {
        var kernel = CreateKernel(requiresApprovalByDefault: false, approvalConfigured: false);

        Should.Throw<UserFriendlyException>(
            () => AutomationPlanValidator.Validate(kernel, [CreateStep(null, AutomationStepExecutionType.Direct)])
        );
        AutomationPlanValidator.Validate(kernel, [CreateStep(null, AutomationStepExecutionType.AIAssisted)]);
    }

    [Theory]
    [InlineData("Local-Run")]
    [InlineData("Run")]
    public void Known_action_should_pass(string action)
    {
        var kernel = CreateKernel(requiresApprovalByDefault: false, approvalConfigured: false);
        var step = CreateStep(action, AutomationStepExecutionType.Direct, eventDataTemplate: true);

        AutomationPlanValidator.Validate(kernel, [step]);

        step.Description.ShouldBe("Does a thing");
    }

    [Fact]
    public void Direct_local_tool_should_be_marked_in_the_plan()
    {
        var kernel = CreateKernel(requiresApprovalByDefault: true, approvalConfigured: true);
        var step = CreateStep("Local-Run", AutomationStepExecutionType.Direct);

        AutomationPlanValidator.Validate(kernel, [step]);

        step.Description.ShouldNotBeNull().ShouldContain("[Runs the local tool 'Local-Run' directly]");
    }

    [Fact]
    public void Event_data_into_a_direct_local_tool_should_be_allowed_only_behind_an_approval()
    {
        var withApproval = CreateKernel(requiresApprovalByDefault: true, approvalConfigured: true);
        var withoutApproval = CreateKernel(requiresApprovalByDefault: true, approvalConfigured: false);
        var step = CreateStep("Local-Run", AutomationStepExecutionType.Direct, eventDataTemplate: true);

        AutomationPlanValidator.Validate(withApproval, [step]);

        Should.Throw<UserFriendlyException>(
            () => AutomationPlanValidator.Validate(withoutApproval, [CreateStep("Local-Run", AutomationStepExecutionType.Direct, eventDataTemplate: true)])
        );
    }

    [Fact]
    public void Event_data_into_ai_assisted_step_should_not_be_blocked()
    {
        var kernel = CreateKernel(requiresApprovalByDefault: true, approvalConfigured: false);

        AutomationPlanValidator.Validate(kernel, [CreateStep("Local-Run", AutomationStepExecutionType.AIAssisted, eventDataTemplate: true)]);
    }

    private static AutomationStepDto CreateStep(string? action, AutomationStepExecutionType type, bool eventDataTemplate = false) =>
        new()
        {
            Order = 1,
            Name = "Step",
            Description = "Does a thing",
            Action = action,
            ExecutionType = type,
            Parameters = eventDataTemplate
                ? [new AutomationStepParameterDto("command", "{{EventData.Text}}") { IsTemplate = true }]
                : [new AutomationStepParameterDto("command", "ls")]
        };

    private static Kernel CreateKernel(bool requiresApprovalByDefault, bool approvalConfigured)
    {
        var kernel = new Kernel();
        var function = KernelFunctionFactory.CreateFromMethod(
            (string command) => command,
            new KernelFunctionFromMethodOptions
            {
                FunctionName = "Run",
                AdditionalMetadata = new ReadOnlyDictionary<string, object?>(
                    new Dictionary<string, object?> { [AgentPluginToolApproval.DefaultMetadataKey] = requiresApprovalByDefault }
                )
            }
        );
        var plugin = kernel.ImportPluginFromFunctions("Local", [function]);

        if (approvalConfigured)
        {
            ToolApprovalFilter.GetRequiredFunctions(kernel).Add(ToolApprovalFilter.GetKey(plugin["Run"]));
        }

        return kernel;
    }
}