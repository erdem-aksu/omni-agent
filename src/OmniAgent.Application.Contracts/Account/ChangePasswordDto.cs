using Volo.Abp.Auditing;

namespace OmniAgent.Account;

public class ChangePasswordDto
{
    [DisableAuditing]
    public string CurrentPassword { get; set; } = null!;

    [DisableAuditing]
    public string NewPassword { get; set; } = null!;

    [DisableAuditing]
    public string NewPasswordConfirm { get; set; } = null!;
}