namespace OmniAgent.Account;

public class ProfileDto
{
    public string UserName { get; set; } = null!;

    public string Email { get; set; } = null!;

    public string Name { get; set; } = null!;

    public string? DisplayName { get; set; }

    public bool IsExternal { get; set; }

    public bool HasPassword { get; set; }
}