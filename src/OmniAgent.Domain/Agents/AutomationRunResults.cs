using System.Collections.Generic;
using System.Linq;

namespace OmniAgent.Agents;

public static class AutomationRunResults
{
    public static string? Join(IReadOnlyCollection<AutomationRun> runs) =>
        string.Join(
            "\n\n",
            runs.Select(GetResult).Where(x => !string.IsNullOrWhiteSpace(x))
        );

    public static string? FirstError(IReadOnlyCollection<AutomationRun> runs) =>
        runs.FirstOrDefault(x => x.Status != AutomationRunStatus.Completed)?.ErrorMessage;

    private static string? GetResult(AutomationRun run) =>
        run.Steps
            .OrderBy(x => x.Order)
            .LastOrDefault(
                x => x.Status is AutomationStepStatus.Completed or AutomationStepStatus.Skipped
                     && !string.IsNullOrWhiteSpace(x.Result)
            )
            ?.Result;
}