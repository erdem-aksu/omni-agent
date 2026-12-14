using System;
using Volo.Abp.Auditing;

namespace OmniAgent.Nodes;

public class NodeEnrollResultDto
{
    public Guid NodeId { get; set; }

    public string NodeName { get; set; } = null!;

    [DisableAuditing]
    public string Token { get; set; } = null!;
}