using System.Collections.Generic;

namespace OmniAgent.Twitter.Models;

public class TweetWithheld
{
    public bool Copyright { get; set; }

    public List<string> CountryCodes { get; set; } = [];

    public string Scope { get; set; } = "tweet";
}