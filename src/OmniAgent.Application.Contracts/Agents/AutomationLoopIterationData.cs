using System.Collections.Generic;

namespace OmniAgent.Agents;

/// <summary>
/// One finished loop iteration as the server recorded it, so a dispatched step can render the
/// same <c>LoopIterations</c> template data the run used before.
/// </summary>
public class AutomationLoopIterationData
{
    public int LoopStepOrder { get; set; }

    public int Index { get; set; }

    public Dictionary<int, AutomationStepResumeData> StepResults { get; set; } = [];
}