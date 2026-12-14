namespace OmniAgent.Account;

public class TwoFactorStatusDto
{
    public bool IsEnabled { get; set; }

    public int RecoveryCodesLeft { get; set; }
}