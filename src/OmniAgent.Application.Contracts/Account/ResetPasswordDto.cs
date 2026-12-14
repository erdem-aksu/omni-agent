using Volo.Abp.Auditing;

namespace OmniAgent.Account;

public class ResetPasswordDto
{
    public string Email { get; set; } = null!;

    [DisableAuditing]
    public string Token { get; set; } = null!;

    [DisableAuditing]
    public string Password { get; set; } = null!;
}