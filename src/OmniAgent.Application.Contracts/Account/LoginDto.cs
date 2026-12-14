using Volo.Abp.Auditing;

namespace OmniAgent.Account;

public class LoginDto
{
    public string Email { get; set; } = null!;

    [DisableAuditing]
    public string Password { get; set; } = null!;
}