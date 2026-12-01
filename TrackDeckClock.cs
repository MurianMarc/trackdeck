namespace TrackDeck;

internal sealed class TrackDeckClock(TimeProvider system)
{
    public DateTimeOffset UtcNow => system.GetUtcNow();
    public DateTimeOffset LocalTime(DateTimeOffset utc) => TimeZoneInfo.ConvertTime(utc, system.LocalTimeZone);
}
