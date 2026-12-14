namespace OmniAgent.Twitter.Models;

public class NoteTweet
{
    public FullTextEntities? Entities { get; set; }

    public string Text { get; set; } = null!;
}