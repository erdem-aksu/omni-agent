using System;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Volo.Abp.DependencyInjection;
using Xunit;

namespace OmniAgent.Agents;

public class AutomationUpsertDtoValidatorTests : OmniAgentApplicationTestBase<OmniAgentApplicationTestModule>
{
    private AutomationUpsertDtoValidator CreateValidator() =>
        new(ServiceProvider.GetRequiredService<IAbpLazyServiceProvider>());

    [Fact]
    public void Compensate_policy_should_require_another_existing_compensation_step()
    {
        var validator = CreateValidator();

        var missing = CreateAutomation(
            new AutomationStepUpsertDto
            {
                Order = 1,
                Name = "A",
                ExecutionType = AutomationStepExecutionType.Direct,
                Action = "Local-A",
                ErrorPolicy = AutomationStepErrorPolicy.Compensate
            }
        );
        var missingResult = validator.Validate(missing);
        missingResult.IsValid.ShouldBeFalse();
        missingResult.Errors.ShouldContain(x => x.PropertyName.Contains(nameof(AutomationStepUpsertDto.CompensateStepOrder)));

        var self = CreateAutomation(
            new AutomationStepUpsertDto
            {
                Order = 1,
                Name = "A",
                ExecutionType = AutomationStepExecutionType.Direct,
                Action = "Local-A",
                ErrorPolicy = AutomationStepErrorPolicy.Compensate,
                CompensateStepOrder = 1
            }
        );
        validator.Validate(self).IsValid.ShouldBeFalse();

        var valid = CreateAutomation(
            new AutomationStepUpsertDto
            {
                Order = 1,
                Name = "A",
                ExecutionType = AutomationStepExecutionType.Direct,
                Action = "Local-A"
            },
            new AutomationStepUpsertDto
            {
                Order = 2,
                Name = "B",
                ExecutionType = AutomationStepExecutionType.Direct,
                Action = "Local-B",
                ErrorPolicy = AutomationStepErrorPolicy.Compensate,
                CompensateStepOrder = 1
            }
        );
        validator.Validate(valid).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Step_timeout_should_not_exceed_the_automation_timeout()
    {
        var validator = CreateValidator();
        var automation = CreateAutomation(
            new AutomationStepUpsertDto
            {
                Order = 1,
                Name = "A",
                ExecutionType = AutomationStepExecutionType.Direct,
                Action = "Local-A",
                TimeoutSeconds = 120
            }
        );
        automation.Timeout = TimeSpan.FromSeconds(60);

        var result = validator.Validate(automation);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(x => x.PropertyName == "Steps[0].TimeoutSeconds");

        automation.Timeout = TimeSpan.FromSeconds(300);
        validator.Validate(automation).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Step_timeout_should_be_within_the_limit()
    {
        var validator = CreateValidator();
        var automation = CreateAutomation(
            new AutomationStepUpsertDto
            {
                Order = 1,
                Name = "A",
                ExecutionType = AutomationStepExecutionType.Direct,
                Action = "Local-A",
                TimeoutSeconds = AutomationRunLimits.MaxStepTimeoutSeconds + 1
            }
        );

        validator.Validate(automation).IsValid.ShouldBeFalse();

        automation.Steps[0].TimeoutSeconds = AutomationRunLimits.MaxStepTimeoutSeconds;
        validator.Validate(automation).IsValid.ShouldBeTrue();
    }

    private static AutomationUpsertDto CreateAutomation(params AutomationStepUpsertDto[] steps) =>
        new()
        {
            Name = "Nightly",
            Description = "Runs",
            Type = AutomationType.Manual,
            Priority = AutomationPriority.Normal,
            Status = AutomationStatus.Pending,
            StepMode = StepExecutionMode.Sequential,
            Steps = [.. steps]
        };
}