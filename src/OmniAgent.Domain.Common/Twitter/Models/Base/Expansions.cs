using System.Collections.Generic;

namespace OmniAgent.Twitter.Models.Base;

public class Expansions
{
    public List<Media>? Media { get; set; }

    public List<Place>? Places { get; set; }

    public List<Poll>? Polls { get; set; }

    public List<Topic>? Topics { get; set; }

    public List<Tweet>? Tweets { get; set; }

    public List<User>? Users { get; set; }
}