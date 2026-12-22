namespace OmniAgent.Emailing.Models;

public class AutomationPausedEmailModel
{
    public string AutomationName { get; set; } = null!;

    public int FailureCount { get; set; }
}