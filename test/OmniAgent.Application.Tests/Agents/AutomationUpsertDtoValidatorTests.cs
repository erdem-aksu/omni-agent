using System;
using System.Linq;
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
                TimeoutSeconds = AgentRunLimits.MaxStepTimeoutSeconds + 1
            }
        );

        validator.Validate(automation).IsValid.ShouldBeFalse();

        automation.Steps[0].TimeoutSeconds = AgentRunLimits.MaxStepTimeoutSeconds;
        validator.Validate(automation).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Loop_end_step_should_be_an_existing_step_after_the_loop_start()
    {
        var validator = CreateValidator();

        var missing = CreateAutomation(
            new AutomationStepUpsertDto
            {
                Order = 1,
                Name = "Loop",
                ExecutionType = AutomationStepExecutionType.Direct,
                LoopEndOrder = 2,
                MaxIterations = 2
            },
            new AutomationStepUpsertDto
            {
                Order = 3,
                Name = "B",
                ExecutionType = AutomationStepExecutionType.Direct,
                Action = "Local-B"
            }
        );
        var missingResult = validator.Validate(missing);
        missingResult.IsValid.ShouldBeFalse();
        missingResult.Errors.ShouldContain(x => x.PropertyName.Contains(nameof(AutomationStepUpsertDto.LoopEndOrder)));

        var valid = CreateAutomation(
            new AutomationStepUpsertDto
            {
                Order = 1,
                Name = "Loop",
                ExecutionType = AutomationStepExecutionType.Direct,
                LoopEndOrder = 2,
                MaxIterations = 2
            },
            new AutomationStepUpsertDto
            {
                Order = 2,
                Name = "B",
                ExecutionType = AutomationStepExecutionType.Direct,
                Action = "Local-B"
            }
        );
        validator.Validate(valid).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Nested_loops_should_be_rejected()
    {
        var validator = CreateValidator();
        var automation = CreateAutomation(
            new AutomationStepUpsertDto
            {
                Order = 1,
                Name = "Outer",
                ExecutionType = AutomationStepExecutionType.Direct,
                LoopEndOrder = 4,
                MaxIterations = 2
            },
            new AutomationStepUpsertDto { Order = 2, Name = "A", ExecutionType = AutomationStepExecutionType.Direct, Action = "Local-A" },
            new AutomationStepUpsertDto
            {
                Order = 3,
                Name = "Inner",
                ExecutionType = AutomationStepExecutionType.Direct,
                LoopEndOrder = 4,
                MaxIterations = 2
            },
            new AutomationStepUpsertDto { Order = 4, Name = "B", ExecutionType = AutomationStepExecutionType.Direct, Action = "Local-B" }
        );

        var result = validator.Validate(automation);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(x => x.PropertyName.Contains(nameof(AutomationStepUpsertDto.LoopEndOrder)));
    }

    [Fact]
    public void Loops_should_be_rejected_in_parallel_mode()
    {
        var validator = CreateValidator();
        var automation = CreateAutomation(
            new AutomationStepUpsertDto
            {
                Order = 1,
                Name = "Loop",
                ExecutionType = AutomationStepExecutionType.Direct,
                LoopEndOrder = 2,
                MaxIterations = 2
            },
            new AutomationStepUpsertDto { Order = 2, Name = "B", ExecutionType = AutomationStepExecutionType.Direct, Action = "Local-B" }
        );
        automation.StepMode = StepExecutionMode.Parallel;

        var result = validator.Validate(automation);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(x => x.PropertyName.Contains(nameof(AutomationUpsertDto.StepMode)));
    }

    [Fact]
    public void Max_concurrency_should_require_for_each_items()
    {
        var validator = CreateValidator();
        var automation = CreateAutomation(
            new AutomationStepUpsertDto
            {
                Order = 1,
                Name = "A",
                ExecutionType = AutomationStepExecutionType.Direct,
                Action = "Local-A",
                MaxConcurrency = 2
            }
        );

        var result = validator.Validate(automation);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(x => x.PropertyName.Contains(nameof(AutomationStepUpsertDto.MaxConcurrency)));

        automation.Steps[0].ForEachItems = "[\"a\", \"b\"]";
        validator.Validate(automation).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Wait_step_should_require_a_delay_or_a_condition_with_timeout()
    {
        var validator = CreateValidator();
        var automation = CreateAutomation(
            new AutomationStepUpsertDto { Order = 1, Name = "Wait", ExecutionType = AutomationStepExecutionType.Wait }
        );

        validator.Validate(automation).IsValid.ShouldBeFalse();

        automation.Steps[0].WaitUntilCondition = "1 == 2";
        validator.Validate(automation).IsValid.ShouldBeFalse();

        automation.Steps[0].WaitTimeoutSeconds = 5;
        validator.Validate(automation).IsValid.ShouldBeTrue();

        automation.Steps[0].WaitUntilCondition = null;
        automation.Steps[0].WaitTimeoutSeconds = null;
        automation.Steps[0].WaitSeconds = 5;
        validator.Validate(automation).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Goal_condition_should_require_an_ai_assisted_step_and_a_round_limit()
    {
        var validator = CreateValidator();

        var onDirectStep = CreateAutomation(
            new AutomationStepUpsertDto
            {
                Order = 1,
                Name = "A",
                ExecutionType = AutomationStepExecutionType.Direct,
                Action = "Local-A",
                GoalCondition = "StepResults.Step1.Result == \"ok\"",
                MaxGoalRounds = 1
            }
        );
        var directResult = validator.Validate(onDirectStep);
        directResult.IsValid.ShouldBeFalse();
        directResult.Errors.ShouldContain(x => x.PropertyName.Contains(nameof(AutomationStepUpsertDto.GoalCondition)));

        var missingRounds = CreateAutomation(GoalStep(null));
        var missingRoundsResult = validator.Validate(missingRounds);
        missingRoundsResult.IsValid.ShouldBeFalse();
        missingRoundsResult.Errors.ShouldContain(x => x.PropertyName.Contains(nameof(AutomationStepUpsertDto.MaxGoalRounds)));

        validator.Validate(CreateAutomation(GoalStep(2))).IsValid.ShouldBeTrue();

        validator.Validate(CreateAutomation(GoalStep(AgentRunLimits.MaxStepIterations + 1))).IsValid.ShouldBeFalse();

        var roundsWithoutGoal = CreateAutomation(GoalStep(2));
        roundsWithoutGoal.Steps[0].GoalCondition = null;
        validator.Validate(roundsWithoutGoal).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void Agent_step_should_require_a_target_agent_but_control_steps_should_not()
    {
        var stepValidator = new AutomationStepUpsertDtoValidator(
            ServiceProvider.GetRequiredService<IAbpLazyServiceProvider>()
        );

        stepValidator.Validate(
            new AutomationStepUpsertDto
            {
                Order = 1,
                Name = "A",
                ExecutionType = AutomationStepExecutionType.Direct,
                Action = "Local-A"
            }
        ).IsValid.ShouldBeFalse();

        stepValidator.Validate(
            new AutomationStepUpsertDto
            {
                Order = 1,
                Name = "A",
                ExecutionType = AutomationStepExecutionType.Direct,
                Action = "Local-A",
                TargetAgentId = Guid.NewGuid()
            }
        ).IsValid.ShouldBeTrue();

        stepValidator.Validate(
            new AutomationStepUpsertDto
            {
                Order = 1,
                Name = "Wait",
                ExecutionType = AutomationStepExecutionType.Wait,
                WaitSeconds = 1
            }
        ).IsValid.ShouldBeTrue();

        stepValidator.Validate(
            new AutomationStepUpsertDto
            {
                Order = 1,
                Name = "Loop",
                ExecutionType = AutomationStepExecutionType.Direct,
                LoopEndOrder = 2,
                MaxIterations = 1
            }
        ).IsValid.ShouldBeTrue();
    }

    private static AutomationStepUpsertDto GoalStep(int? maxGoalRounds) =>
        new()
        {
            Order = 1,
            Name = "AI",
            Description = "Do it",
            ExecutionType = AutomationStepExecutionType.AIAssisted,
            GoalCondition = "StepResults.Step1.Result == \"ok\"",
            MaxGoalRounds = maxGoalRounds,
            TargetAgentId = Guid.NewGuid()
        };

    private static AutomationUpsertDto CreateAutomation(params AutomationStepUpsertDto[] steps) =>
        new()
        {
            Name = "Nightly",
            Description = "Runs",
            Type = AutomationType.Manual,
            Priority = AutomationPriority.Normal,
            Status = AutomationStatus.Pending,
            StepMode = StepExecutionMode.Sequential,
            Steps = steps.Select(
                    step =>
                    {
                        if (AutomationStepTargetRules.RequiresTargetAgent(step.ExecutionType, step.LoopEndOrder))
                        {
                            step.TargetAgentId ??= Guid.NewGuid();
                        }

                        return step;
                    }
                )
                .ToList()
        };
}