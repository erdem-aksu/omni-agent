namespace OmniAgent.Account;

public class TwoFactorSetupDto
{
    public required string SharedKey { get; set; }

    public required string AuthenticatorUri { get; set; }
}