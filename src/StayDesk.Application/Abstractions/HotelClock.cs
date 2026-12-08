namespace StayDesk.Application.Abstractions;

/// <summary>
/// "Today" for the hotel. Use cases take a <see cref="TimeProvider"/> instead of calling DateTime.Now,
/// so tests can pin the date with FakeTimeProvider.
/// </summary>
public static class HotelClock
{
    public static DateOnly Today(this TimeProvider clock) => DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
}
