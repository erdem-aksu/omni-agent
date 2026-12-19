using System;
using System.Collections.Generic;

namespace OmniAgent.Agents.ToolPolicies;

public class ToolPolicyTimeWindow
{
    public List<DayOfWeek> Days { get; set; } = [];

    public TimeSpan? StartTime { get; set; }

    public TimeSpan? EndTime { get; set; }

    public string? TimeZoneId { get; set; }
}