using Volo.Abp.Auditing;

namespace OmniAgent.Nodes;

public class NodeHeartbeatDto
{
    [DisableAuditing]
    public string Token { get; set; } = null!;

    public string? Version { get; set; }
}