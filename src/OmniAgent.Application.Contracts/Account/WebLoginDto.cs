using Volo.Abp.Auditing;

namespace OmniAgent.Account;

public class WebLoginDto
{
    public string Email { get; set; } = null!;

    [DisableAuditing]
    public string Password { get; set; } = null!;

    public bool RememberMe { get; set; }
}