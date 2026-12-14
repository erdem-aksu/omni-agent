using Volo.Abp.Auditing;

namespace OmniAgent.Account;

public class ChangeEmailDto
{
    [DisableAuditing]
    public string CurrentPassword { get; set; } = null!;

    public string NewEmail { get; set; } = null!;
}