namespace OmniAgent.Twitter.Models;

public class MentionEntity
{
    public int End { get; set; }

    public int Start { get; set; }

    public string Username { get; set; } = null!;

    public string Id { get; set; } = null!;
}