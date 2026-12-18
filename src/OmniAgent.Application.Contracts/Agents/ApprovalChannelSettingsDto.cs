using System.Collections.Generic;

namespace OmniAgent.Agents;

public class ApprovalChannelSettingsDto
{
    public string Name { get; set; } = null!;

    public string DisplayName { get; set; } = null!;

    public string? Description { get; set; }

    public bool IsConfigured { get; set; }

    public List<ApprovalChannelSettingDto> Settings { get; set; } = [];
}