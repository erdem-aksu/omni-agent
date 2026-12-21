namespace OmniAgent.Agents;

public class AutomationEditDto
{
    public bool IsSystem { get; set; }

    public AutomationUpsertDto Automation { get; set; } = new();
}