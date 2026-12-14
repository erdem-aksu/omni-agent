using System;
using System.Collections.Generic;

namespace OmniAgent.Twitter.Models;

public class User
{
    public string Id { get; set; } = null!;

    public string Name { get; set; } = null!;

    public string Username { get; set; } = null!;

    public Affiliation? Affiliation { get; set; }

    public List<ConnectionStatus>? ConnectionStatus { get; set; }

    public DateTime CreatedAt { get; set; }

    public string? Description { get; set; }

    public Entities? Entities { get; set; }

    public string? Location { get; set; }

    public string? MostRecentTweetId { get; set; }

    public string? PinnedTweetId { get; set; }

    public string? ProfileBannerUrl { get; set; }

    public string? ProfileImageUrl { get; set; }

    public bool Protected { get; set; }

    public UserPublicMetrics? PublicMetrics { get; set; }

    public bool ReceivesYourDm { get; set; }

    public string? SubscriptionType { get; set; }

    public string? Url { get; set; }

    public bool Verified { get; set; }

    public VerifiedType? VerifiedType { get; set; }

    public UserWithheld? Withheld { get; set; }
}