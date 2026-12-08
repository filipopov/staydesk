using StayDesk.Domain.Common;
using StayDesk.Domain.Guests;
using StayDesk.Domain.Rooms;

namespace StayDesk.Domain.Reservations;

public enum ReservationStatus
{
    Booked,
    CheckedIn,
    CheckedOut,
    Cancelled,
}

/// <summary>
/// The reservation lifecycle: Booked → CheckedIn → CheckedOut, or Booked → Cancelled.
/// Methods that end a stay return the nights they give back, so the caller can release inventory.
/// </summary>
public class Reservation
{
    private Reservation()
    {
        // Used by EF Core.
    }

    public Reservation(string confirmationCode, Guest guest, RoomType roomType, StayDates stay, int adults, DateTimeOffset createdAt)
    {
        if (adults < 1 || adults > roomType.Capacity)
        {
            throw new DomainException(ErrorCodes.CapacityExceeded, $"{roomType.Name} sleeps 1 to {roomType.Capacity} adults.");
        }

        ConfirmationCode = confirmationCode;
        Guest = guest;
        RoomType = roomType;
        RoomTypeId = roomType.Id;
        Arrival = stay.Arrival;
        Departure = stay.Departure;
        Adults = adults;
        TotalAmount = roomType.PriceFor(stay);
        Status = ReservationStatus.Booked;
        CreatedAt = createdAt;
    }

    public int Id { get; private set; }

    public string ConfirmationCode { get; private set; } = null!;

    public int GuestId { get; private set; }

    public Guest Guest { get; private set; } = null!;

    public int RoomTypeId { get; private set; }

    public RoomType RoomType { get; private set; } = null!;

    public int? RoomId { get; private set; }

    public Room? Room { get; private set; }

    public DateOnly Arrival { get; private set; }

    public DateOnly Departure { get; private set; }

    public int Adults { get; private set; }

    public ReservationStatus Status { get; private set; }

    public decimal TotalAmount { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public StayDates Stay => new(Arrival, Departure);

    public void CheckIn(Room room, DateOnly today)
    {
        EnsureStatus(ReservationStatus.Booked, "checked in");

        if (today < Arrival || today >= Departure)
        {
            throw new DomainException(ErrorCodes.OutsideStayDates, "Check-in is only possible between arrival and departure.");
        }

        if (room.RoomTypeId != RoomTypeId)
        {
            throw new DomainException(ErrorCodes.WrongRoomType, $"Room {room.Number} is not a {RoomType.Name}.");
        }

        if (room.Housekeeping != HousekeepingStatus.Clean)
        {
            throw new DomainException(ErrorCodes.RoomNotReady, $"Room {room.Number} is {room.Housekeeping}.");
        }

        Room = room;
        RoomId = room.Id;
        Status = ReservationStatus.CheckedIn;
    }

    /// <summary>Checks the guest out and marks the room dirty. Returns the unused nights of an early departure.</summary>
    public IReadOnlyList<DateOnly> CheckOut(DateOnly today)
    {
        EnsureStatus(ReservationStatus.CheckedIn, "checked out");

        var room = Room ?? throw new InvalidOperationException("A checked-in reservation must have its room loaded.");
        room.SetHousekeeping(HousekeepingStatus.Dirty);
        Status = ReservationStatus.CheckedOut;

        // Leaving on the morning of `today` frees tonight and every later night of the booking.
        return Stay.EachNight().Where(night => night >= today).ToList();
    }

    /// <summary>Cancels the booking. Returns every night it held.</summary>
    public IReadOnlyList<DateOnly> Cancel()
    {
        EnsureStatus(ReservationStatus.Booked, "cancelled");
        Status = ReservationStatus.Cancelled;
        return Stay.EachNight().ToList();
    }

    private void EnsureStatus(ReservationStatus expected, string action)
    {
        if (Status != expected)
        {
            throw new DomainException(ErrorCodes.InvalidState, $"Only {expected} reservations can be {action}; this one is {Status}.");
        }
    }
}
