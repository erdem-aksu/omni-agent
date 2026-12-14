using Volo.Abp.Auditing;

namespace OmniAgent.Nodes;

public class NodeEnrollDto
{
    [DisableAuditing]
    public string RegistrationToken { get; set; } = null!;

    public string Name { get; set; } = null!;
}