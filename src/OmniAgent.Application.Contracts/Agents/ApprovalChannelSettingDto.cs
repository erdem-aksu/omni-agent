namespace OmniAgent.Agents;

public class ApprovalChannelSettingDto
{
    public string Name { get; set; } = null!;

    public string DisplayName { get; set; } = null!;

    public bool IsSecret { get; set; }

    public bool HasValue { get; set; }

    public string? Value { get; set; }
}