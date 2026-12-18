namespace OmniAgent.Agents;

public class ApprovalChannelDto
{
    public string Name { get; set; } = null!;

    public string DisplayName { get; set; } = null!;

    public string UserIdLabel { get; set; } = null!;

    public string RecipientIdLabel { get; set; } = null!;

    public string? ApproversHelp { get; set; }

    public bool IsConfigured { get; set; }
}