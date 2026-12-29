using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace KiryanaPOS.Infrastructure.Persistence;

/// <summary>
/// Stores every timestamp as an INTEGER count of UTC ticks. This keeps chronological ordering,
/// range filters and unique indexes portable across SQLite and PostgreSQL, and avoids the
/// SQLite provider's inability to ORDER BY the default DateTimeOffset text representation.
/// Values with a non-zero offset are normalized to UTC when written.
/// </summary>
public sealed class UtcDateTimeOffsetConverter : ValueConverter<DateTimeOffset, long>
{
    public UtcDateTimeOffsetConverter()
        : base(
            value => value.UtcTicks,
            value => new DateTimeOffset(value, TimeSpan.Zero))
    {
    }
}
