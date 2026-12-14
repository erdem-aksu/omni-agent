using System;
using Volo.Abp.Auditing;

namespace OmniAgent.Nodes;

public class NodeRegistrationTokenDto
{
    [DisableAuditing]
    public string Token { get; set; } = null!;

    public DateTime ExpiresAtUtc { get; set; }
}