using System;
using System.Collections.Generic;

namespace OmniAgent.Twitter.Models;

public class Poll
{
    public string Id { get; set; } = null!;

    public List<PollOption> Options { get; set; } = null!;

    public int DurationMinutes { get; set; }

    public DateTime EndDateTime { get; set; }

    public VotingStatus VotingStatus { get; set; }
}