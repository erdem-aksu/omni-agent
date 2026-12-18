using System;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace OmniAgent.EntityFrameworkCore;

public class UtcDateTimeValueConverter(string propertyName) : ValueConverter<DateTime, DateTime>(
    x => ToProvider(x, propertyName),
    x => DateTime.SpecifyKind(x, DateTimeKind.Utc)
)
{
    public static DateTime ToProvider(DateTime value, string propertyName) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ when value == DateTime.MinValue || value == DateTime.MaxValue => value,
        _ => throw new InvalidOperationException(
            $"'{propertyName}' got a DateTime of kind Unspecified ({value:O}). Only UTC values can be stored; convert it with ZonedTime.ToUtc first."
        )
    };
}

public class UtcNullableDateTimeValueConverter(string propertyName) : ValueConverter<DateTime?, DateTime?>(
    x => x.HasValue ? UtcDateTimeValueConverter.ToProvider(x.Value, propertyName) : x,
    x => x.HasValue ? DateTime.SpecifyKind(x.Value, DateTimeKind.Utc) : x
);