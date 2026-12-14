namespace OmniAgent.Identity;

public class UserTokenLimitUpdateDto
{
    // Null means the default limit applies, zero means unlimited.
    public long? Limit { get; set; }
}