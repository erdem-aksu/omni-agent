namespace OmniAgent.Agents;

public class AgentRunReportResultDto
{
    public bool AlreadyStarted { get; set; }

    public AgentStepDispatchResultDto? ExistingStepResult { get; set; }

    public bool AutomationPaused { get; set; }

    public int ConsecutiveFailures { get; set; }
}