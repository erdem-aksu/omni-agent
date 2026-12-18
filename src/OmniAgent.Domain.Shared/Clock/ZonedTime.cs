using System;

namespace OmniAgent.Clock;

public static class ZonedTime
{
    public static DateTime ToUtc(DateTime value, TimeZoneInfo? zone)
    {
        if (value.Kind == DateTimeKind.Utc)
        {
            return value;
        }

        if (value.Kind == DateTimeKind.Local)
        {
            return value.ToUniversalTime();
        }

        if (zone == null)
        {
            return DateTime.SpecifyKind(value, DateTimeKind.Utc);
        }

        // An autumn wall time happens twice; the earlier instant has the larger offset.
        if (zone.IsAmbiguousTime(value))
        {
            return DateTime.SpecifyKind(value - zone.GetAmbiguousTimeOffsets(value).Max(), DateTimeKind.Utc);
        }

        // A spring wall time never happens; move it past the skipped hour.
        if (zone.IsInvalidTime(value))
        {
            value += zone.GetUtcOffset(value.AddDays(1)) - zone.GetUtcOffset(value.AddDays(-1));
        }

        return TimeZoneInfo.ConvertTimeToUtc(value, zone);
    }

    public static DateTime ToLocal(DateTime utc, TimeZoneInfo? zone)
    {
        utc = ToUtc(utc, null);

        return zone == null ? utc : DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeFromUtc(utc, zone), DateTimeKind.Unspecified);
    }
}