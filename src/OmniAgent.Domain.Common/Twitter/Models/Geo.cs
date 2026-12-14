using System.Collections.Generic;

namespace OmniAgent.Twitter.Models;

public class Geo
{
    public double[] Bbox { get; set; } = null!;

    public Point? Geometry { get; set; }

    public Dictionary<string, object>? Properties { get; set; }

    public GeoType Type { get; set; }
}