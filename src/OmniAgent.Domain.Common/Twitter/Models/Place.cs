using System.Collections.Generic;

namespace OmniAgent.Twitter.Models;

public class Place
{
    public string Id { get; set; } = null!;

    public string FullName { get; set; } = null!;

    public List<string>? ContainedWithin { get; set; }

    public string? Country { get; set; }

    public string? CountryCode { get; set; }

    public Geo? Geo { get; set; }

    public string? Name { get; set; }

    public PlaceType? PlaceType { get; set; }
}