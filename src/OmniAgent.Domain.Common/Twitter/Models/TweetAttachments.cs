using System.Collections.Generic;

namespace OmniAgent.Twitter.Models;

public class TweetAttachments
{
    public List<string>? MediaKeys { get; set; }

    public List<string>? MediaSourceTweetId { get; set; }

    public List<string>? PollIds { get; set; }
}