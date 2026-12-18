using System;
using Shouldly;
using Xunit;

namespace OmniAgent.Clock;

public class ZonedTimeTests
{
    private static readonly TimeZoneInfo NewYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");

    private static readonly TimeZoneInfo Istanbul = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");

    [Fact]
    public void Ambiguous_Time_Should_Resolve_To_The_Earlier_Instant() =>
        ZonedTime.ToUtc(new DateTime(2026, 11, 1, 1, 30, 0), NewYork)
            .ShouldBe(new DateTime(2026, 11, 1, 5, 30, 0, DateTimeKind.Utc));

    [Fact]
    public void Invalid_Time_Should_Shift_Forward_By_The_Gap() =>
        ZonedTime.ToUtc(new DateTime(2026, 3, 8, 2, 30, 0), NewYork)
            .ShouldBe(new DateTime(2026, 3, 8, 7, 30, 0, DateTimeKind.Utc));

    [Fact]
    public void Wall_Time_Should_Convert_To_Utc()
    {
        var utc = ZonedTime.ToUtc(new DateTime(2026, 12, 19, 0, 0, 0), Istanbul);

        utc.ShouldBe(new DateTime(2026, 12, 18, 21, 0, 0, DateTimeKind.Utc));
        utc.Kind.ShouldBe(DateTimeKind.Utc);
    }

    [Fact]
    public void Null_Zone_Should_Keep_The_Value_As_Utc()
    {
        var value = new DateTime(2026, 12, 18, 10, 15, 0);

        var utc = ZonedTime.ToUtc(value, null);
        var local = ZonedTime.ToLocal(value, null);

        utc.Ticks.ShouldBe(value.Ticks);
        utc.Kind.ShouldBe(DateTimeKind.Utc);
        local.Ticks.ShouldBe(value.Ticks);
        local.Kind.ShouldBe(DateTimeKind.Utc);
    }

    [Fact]
    public void Utc_Value_Should_Pass_Unchanged()
    {
        var value = new DateTime(2026, 11, 1, 1, 30, 0, DateTimeKind.Utc);

        ZonedTime.ToUtc(value, NewYork).ShouldBe(value);
    }

    [Theory]
    [InlineData("America/New_York")]
    [InlineData("Europe/Istanbul")]
    public void ToLocal_And_ToUtc_Should_Round_Trip(string zoneId)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(zoneId);
        var utc = new DateTime(2026, 7, 4, 16, 45, 0, DateTimeKind.Utc);

        var local = ZonedTime.ToLocal(utc, zone);

        local.Kind.ShouldBe(DateTimeKind.Unspecified);
        local.ShouldBe(utc + zone.GetUtcOffset(utc));
        ZonedTime.ToUtc(local, zone).ShouldBe(utc);
    }
}