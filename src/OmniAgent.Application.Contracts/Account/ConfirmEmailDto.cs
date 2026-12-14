using Volo.Abp.Auditing;

namespace OmniAgent.Account;

public class ConfirmEmailDto
{
    public string Email { get; set; } = null!;

    [DisableAuditing]
    public string Token { get; set; } = null!;
}