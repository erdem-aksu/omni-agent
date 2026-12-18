using System.Collections.Generic;

namespace OmniAgent.Agents;

public class ApprovalChannelSettingsUpdateDto
{
    public string Channel { get; set; } = null!;

    public Dictionary<string, string?> Values { get; set; } = [];
}