using System;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Timing;

namespace OmniAgent.Clock;

public class DateTimeHelper : ITransientDependency
{
    private ITimezoneProvider TimezoneProvider { get; }

    private ICurrentTimezoneProvider CurrentTimezoneProvider { get; }

    public DateTime Now => ConvertToCurrentTime(DateTime.UtcNow);

    public DateTimeHelper(
        ITimezoneProvider timezoneProvider,
        ICurrentTimezoneProvider currentTimezoneProvider)
    {
        TimezoneProvider = timezoneProvider;
        CurrentTimezoneProvider = currentTimezoneProvider;
    }

    public DateTime ConvertToCurrentTime(DateTime utcDateTime)
    {
        return ConvertToCurrentTime(utcDateTime, DateTimeKind.Utc);
    }

    public DateTime ConvertToCurrentTime(DateTime dateTime, DateTimeKind sourceDateTimeKind) =>
        ConvertToTimeZone(dateTime, CurrentTimezoneProvider.TimeZone, sourceDateTimeKind);

    public DateTime ConvertToTimeZone(DateTime dateTime, string? timeZone, DateTimeKind sourceDateTimeKind = DateTimeKind.Utc)
    {
        dateTime = DateTime.SpecifyKind(dateTime, sourceDateTimeKind);
        if ((sourceDateTimeKind == DateTimeKind.Local && TimeZoneInfo.Local.IsInvalidTime(dateTime))
            || string.IsNullOrWhiteSpace(timeZone))
        {
            return dateTime;
        }

        TimeZoneInfo timeZoneInfo;
        try
        {
            timeZoneInfo = TimezoneProvider.GetTimeZoneInfo(timeZone);
        }
        catch
        {
            return dateTime;
        }

        return TimeZoneInfo.ConvertTime(dateTime, timeZoneInfo);
    }

    public DateTime ConvertToCurrentTime(DateTime dateTime, TimeZoneInfo sourceTimeZone, TimeZoneInfo destinationTimeZone)
    {
        return sourceTimeZone.IsInvalidTime(dateTime) ? dateTime : TimeZoneInfo.ConvertTime(dateTime, sourceTimeZone, destinationTimeZone);
    }

    public DateTimeOffset ConvertToCurrentTime(DateTimeOffset dateTimeOffset)
    {
        if (string.IsNullOrWhiteSpace(CurrentTimezoneProvider.TimeZone))
        {
            return dateTimeOffset;
        }

        TimeZoneInfo timeZoneInfo;
        try
        {
            timeZoneInfo = TimezoneProvider.GetTimeZoneInfo(CurrentTimezoneProvider.TimeZone);
        }
        catch
        {
            return dateTimeOffset;
        }

        return TimeZoneInfo.ConvertTime(dateTimeOffset, timeZoneInfo);
    }

    public DateTime ConvertToUtcTimeFromCurrent(DateTime currentDateTime) =>
        ConvertToUtcTime(currentDateTime, CurrentTimezoneProvider.TimeZone);

    public DateTime ConvertToUtcTime(DateTime currentDateTime, string? timeZone)
    {
        if (string.IsNullOrWhiteSpace(timeZone))
        {
            return currentDateTime;
        }

        TimeZoneInfo timeZoneInfo;
        try
        {
            timeZoneInfo = TimezoneProvider.GetTimeZoneInfo(timeZone);
        }
        catch
        {
            return currentDateTime;
        }

        currentDateTime = DateTime.SpecifyKind(currentDateTime, DateTimeKind.Unspecified);

        return ConvertToUtcTime(currentDateTime, timeZoneInfo);
    }

    public DateTime ConvertToUtcTime(DateTime dateTime, DateTimeKind sourceDateTimeKind)
    {
        dateTime = DateTime.SpecifyKind(dateTime, sourceDateTimeKind);
        return sourceDateTimeKind == DateTimeKind.Local && TimeZoneInfo.Local.IsInvalidTime(dateTime) ? dateTime : TimeZoneInfo.ConvertTimeToUtc(dateTime);
    }

    public DateTime ConvertToUtcTime(DateTime dateTime, TimeZoneInfo sourceTimeZone)
    {
        if (dateTime.Kind == DateTimeKind.Utc || sourceTimeZone.IsInvalidTime(dateTime))
        {
            return dateTime;
        }

        dateTime = DateTime.SpecifyKind(dateTime, DateTimeKind.Unspecified);

        return TimeZoneInfo.ConvertTimeToUtc(dateTime, sourceTimeZone);
    }
}