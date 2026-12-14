namespace OmniAgent.Twitter.Models;

public class PollOption
{
    public int Position { get; set; }

    public string Label { get; set; } = null!;

    public int Votes { get; set; }
}