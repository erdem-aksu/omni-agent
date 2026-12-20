using System;
using System.Linq;
using Cronos;
using FluentValidation;
using OmniAgent.Validation;
using Volo.Abp.DependencyInjection;
using Base64Url = OmniAgent.Helpers.Base64Url;

namespace OmniAgent.Agents;

public class AutomationUpsertDtoValidator : FluentValidatorBase<AutomationUpsertDto>
{
    public AutomationUpsertDtoValidator(IAbpLazyServiceProvider lazyServiceProvider) : base(lazyServiceProvider)
    {
        RuleFor(t => t.Name).NotEmpty().WithName(L["AutomationName"]);
        RuleFor(t => t.Description).NotEmpty().MaximumLength(32768).WithName(L["AutomationDescription"]);
        RuleFor(t => t.Type).IsInEnum().WithName(L["AutomationType"]);
        RuleFor(t => t.Priority).IsInEnum().WithName(L["AutomationPriority"]);
        RuleFor(t => t.Status).IsInEnum().WithName(L["AutomationStatus"]);
        RuleFor(t => t.StepMode).IsInEnum().WithName(L["StepMode"]);
        RuleFor(t => t.MaxRetries).InclusiveBetween(0, 10).WithName(L["MaxRetries"]);
        RuleFor(t => t.MaxTokens).GreaterThan(0).When(t => t.MaxTokens.HasValue).WithName(L["MaxTokens"]);
        RuleFor(t => t.MaxToolCalls).GreaterThan(0).When(t => t.MaxToolCalls.HasValue).WithName(L["MaxToolCalls"]);
        RuleFor(t => t.MaxModelRequestsPerStep)
            .InclusiveBetween(1, AutomationRunLimits.MaxModelRequestsPerStepLimit)
            .When(t => t.MaxModelRequestsPerStep.HasValue)
            .WithName(L["MaxModelRequestsPerStep"]);
        RuleFor(t => t.MaxConsecutiveFailures)
            .InclusiveBetween(0, AutomationRunLimits.MaxConsecutiveFailuresLimit)
            .When(t => t.MaxConsecutiveFailures.HasValue)
            .WithName(L["MaxConsecutiveFailures"]);
        RuleFor(t => t.Cron)
            .NotEmpty()
            .When(
                x => x.Type == AutomationType.Scheduled && x.Interval == null,
                ApplyConditionTo.CurrentValidator
            )
            .Must(
                s =>
                {
                    if (string.IsNullOrWhiteSpace(s))
                    {
                        return true;
                    }

                    try
                    {
                        CronExpression.Parse(s).GetNextOccurrence(DateTime.UtcNow, TimeZoneInfo.Utc);
                        return true;
                    }
                    catch
                    {
                        return false;
                    }
                }
            )
            .WithName(L["Cron"]);
        RuleFor(t => t.Interval)
            .Null()
            .When(x => x.Cron != null, ApplyConditionTo.CurrentValidator)
            .Must(x => x == null || x >= TimeSpan.FromMinutes(1))
            .WithName(L["Cron"]);
        RuleFor(x => x.EndDate).GreaterThan(t => t.StartDate).When(t => t.StartDate.HasValue && t.EndDate.HasValue).WithMessage(L["EndDateMustBeAfterStartDate"]).WithName(L["EndDate"]);
        RuleFor(t => t.StartDate).LessThan(t => t.EndDate).When(t => t.StartDate.HasValue && t.EndDate.HasValue).WithMessage(L["StartDateMustBeBeforeEndDate"]).WithName(L["StartDate"]);
        RuleFor(t => t.TriggerEventName).NotEmpty().When(t => t.Type == AutomationType.EventTriggered).WithName(L["TriggerEventName"]);
        RuleFor(t => t.WatchPath).NotEmpty().MaximumLength(1024).When(t => t.Type == AutomationType.FileWatcher).WithName(L["WatchPath"]);
        RuleFor(t => t.WatchFilter).MaximumLength(260).WithName(L["WatchFilter"]);
        RuleFor(t => t.WatchChangeTypes)
            .Must(x => x != FileWatchChangeTypes.None && (x & ~FileWatchChangeTypes.All) == 0)
            .When(t => t.Type == AutomationType.FileWatcher)
            .WithMessage(L["Validation:InvalidValue", L["WatchChangeTypes"]])
            .WithName(L["WatchChangeTypes"]);

        RuleFor(t => t.ApiKey)
            .MaximumLength(256)
            .Must(
                s =>
                {
                    if (string.IsNullOrWhiteSpace(s))
                    {
                        return true;
                    }

                    try
                    {
                        var decoded = Base64Url.Decode(s);
                        return decoded.Length is >= 30 and <= 50;
                    }
                    catch
                    {
                        return false;
                    }
                }
            )
            .When(t => !string.IsNullOrEmpty(t.ApiKey))
            .WithMessage(L["Validation:InvalidValue", L["ApiKey"]])
            .WithName(L["ApiKey"]);

        RuleFor(t => t.Steps)
            .Must(x => x.DistinctBy(s => s.Order).Count() == x.Count)
            .WithMessage(L["Validation:MustBeUnique", L["AutomationSteps"]])
            .Must(m => m is not { Count: > 100 })
            .WithMessage(L["Validation:ListCountExceedsLimit", 100])
            .WithName(L["AutomationSteps"])
            .ForEach(x => x.SetValidator(new AutomationStepUpsertDtoValidator(LazyServiceProvider)));
        RuleForEach(t => t.Steps)
            .Custom(
                (step, ruleContext) =>
                {
                    if (step.CompensateStepOrder is not { } compensateOrder)
                    {
                        return;
                    }

                    if (ruleContext.InstanceToValidate.Steps.Any(s => s.Order == compensateOrder && !ReferenceEquals(s, step)))
                    {
                        return;
                    }

                    ruleContext.AddFailure(
                        nameof(AutomationStepUpsertDto.CompensateStepOrder),
                        L["Validation:CompensateStepMustExist"]
                    );
                }
            );
        RuleForEach(t => t.Steps)
            .Custom(
                (step, ruleContext) =>
                {
                    if (ruleContext.InstanceToValidate.Timeout is not { } timeout)
                    {
                        return;
                    }

                    var limit = (int) timeout.TotalSeconds;

                    foreach (var (seconds, propertyName) in new (int? Seconds, string PropertyName)[]
                             {
                                 (step.TimeoutSeconds, nameof(AutomationStepUpsertDto.TimeoutSeconds)),
                                 (step.WaitSeconds, nameof(AutomationStepUpsertDto.WaitSeconds)),
                                 (step.WaitTimeoutSeconds, nameof(AutomationStepUpsertDto.WaitTimeoutSeconds))
                             })
                    {
                        if (seconds is { } value && value > timeout.TotalSeconds)
                        {
                            ruleContext.AddFailure(propertyName, L["Validation:StepTimeoutExceedsAutomationTimeout", limit]);
                        }
                    }
                }
            );
        RuleForEach(t => t.Steps)
            .Custom(
                (step, ruleContext) =>
                {
                    if (step.LoopEndOrder is not { } endOrder)
                    {
                        return;
                    }

                    var steps = ruleContext.InstanceToValidate.Steps;

                    if (steps.All(s => s.Order != endOrder || ReferenceEquals(s, step)))
                    {
                        ruleContext.AddFailure(nameof(AutomationStepUpsertDto.LoopEndOrder), L["Validation:LoopEndStepMustExist"]);

                        return;
                    }

                    if (steps.Any(s => s.LoopEndOrder.HasValue && s.Order > step.Order && s.Order <= endOrder))
                    {
                        ruleContext.AddFailure(nameof(AutomationStepUpsertDto.LoopEndOrder), L["Validation:NestedLoopsNotSupported"]);
                    }
                }
            );
        RuleFor(t => t)
            .Custom(
                (automation, ruleContext) =>
                {
                    if (automation.StepMode == StepExecutionMode.Parallel && automation.Steps.Any(s => s.LoopEndOrder.HasValue))
                    {
                        ruleContext.AddFailure(nameof(AutomationUpsertDto.StepMode), L["Validation:LoopsNotAllowedInParallelMode"]);
                    }
                }
            );
    }
}