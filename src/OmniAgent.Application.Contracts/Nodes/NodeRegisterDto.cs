using System.Collections.Generic;
using Volo.Abp.Auditing;

namespace OmniAgent.Nodes;

public class NodeRegisterDto
{
    [DisableAuditing]
    public string Token { get; set; } = null!;

    public string? Version { get; set; }

    public List<string> Capabilities { get; set; } = [];
}