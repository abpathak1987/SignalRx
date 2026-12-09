using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace SignalRx.Infrastructure.Persistence;

/// <summary>
/// SQL Server does not store the time zone. Without this, the API would send times without the "Z" for UTC
/// and browsers would read them as local time.
/// </summary>
public class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    value => value,
    value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
