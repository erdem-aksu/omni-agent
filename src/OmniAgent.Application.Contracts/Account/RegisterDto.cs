using Volo.Abp.Auditing;

namespace OmniAgent.Account;

public class RegisterDto
{
    public string Name { get; set; } = null!;

    public string Email { get; set; } = null!;

    [DisableAuditing]
    public string Password { get; set; } = null!;

    public bool MembershipAgreement { get; set; }

    public bool ContactPermission { get; set; }
}