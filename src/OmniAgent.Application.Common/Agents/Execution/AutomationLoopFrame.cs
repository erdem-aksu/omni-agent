using System.Collections.Generic;

namespace OmniAgent.Agents.Execution;

public sealed class AutomationLoopFrame
{
    public int LoopStepOrder { get; init; }

    public int EndOrder { get; init; }

    public int MaxIterations { get; init; }

    public string? UntilCondition { get; init; }

    public int Index { get; set; }

    public List<AutomationLoopIteration> Iterations { get; } = [];
}