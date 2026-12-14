namespace OmniAgent.Identity;

public class UserTokenLimitDto
{
    // Null means the default limit applies, zero means unlimited.
    public long? Limit { get; set; }

    // Zero means unlimited.
    public long DefaultLimit { get; set; }

    public long Used { get; set; }
}