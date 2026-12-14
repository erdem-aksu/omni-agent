using System.Collections.Generic;

namespace OmniAgent.Twitter.Models;

public class UrlEntity
{
    public int End { get; set; }

    public int Start { get; set; }

    public string Url { get; set; } = null!;

    public string? Description { get; set; }

    public string? DisplayUrl { get; set; }

    public string ExpandedUrl { get; set; } = null!;

    public List<UrlImage>? Images { get; set; }

    public string MediaKey { get; set; } = null!;

    public int Status { get; set; }

    public string Title { get; set; } = null!;

    public string UnwoundUrl { get; set; } = null!;
}