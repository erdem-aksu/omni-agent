using System.Collections.Generic;

namespace OmniAgent.Agents.Execution;

public sealed class AutomationLoopIteration
{
    public int LoopStepOrder { get; init; }

    public int Index { get; init; }

    public int Number => Index + 1;

    public Dictionary<int, StepExecutionResult> StepResults { get; init; } = [];
}