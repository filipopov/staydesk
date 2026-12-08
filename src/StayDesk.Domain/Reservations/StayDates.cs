using StayDesk.Domain.Common;

namespace StayDesk.Domain.Reservations;

/// <summary>
/// A stay from <see cref="Arrival"/> up to, but not including, <see cref="Departure"/>.
/// A guest arriving on the 10th and leaving on the 12th uses the nights of the 10th and the 11th.
/// </summary>
public readonly record struct StayDates
{
    public const int MaxNights = 30;

    public StayDates(DateOnly arrival, DateOnly departure)
    {
        if (departure <= arrival)
        {
            throw new DomainException(ErrorCodes.InvalidDates, "Departure must be after arrival.");
        }

        if (departure.DayNumber - arrival.DayNumber > MaxNights)
        {
            throw new DomainException(ErrorCodes.InvalidDates, $"A stay can be at most {MaxNights} nights.");
        }

        Arrival = arrival;
        Departure = departure;
    }

    public DateOnly Arrival { get; }

    public DateOnly Departure { get; }

    public int Nights => Departure.DayNumber - Arrival.DayNumber;

    public IEnumerable<DateOnly> EachNight()
    {
        for (var night = Arrival; night < Departure; night = night.AddDays(1))
        {
            yield return night;
        }
    }
}
