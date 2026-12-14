using Volo.Abp.Auditing;

namespace OmniAgent.Agents;

public class ApprovalDecisionDto
{
    [DisableAuditing]
    public string Token { get; set; } = null!;

    public string ExternalId { get; set; } = null!;
}