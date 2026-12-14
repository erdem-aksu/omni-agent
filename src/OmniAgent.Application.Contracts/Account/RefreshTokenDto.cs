using Volo.Abp.Auditing;

namespace OmniAgent.Account;

public class RefreshTokenDto
{
    [DisableAuditing]
    public string RefreshToken { get; set; } = null!;
}