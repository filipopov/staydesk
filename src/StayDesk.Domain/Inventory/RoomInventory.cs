using StayDesk.Domain.Common;

namespace StayDesk.Domain.Inventory;

/// <summary>
/// How many rooms of one type are sold for one night. Every booking increments one row per night.
/// <see cref="Version"/> is an optimistic-concurrency token: two bookings racing for the last room
/// both read Booked = n, but only the first UPDATE ... WHERE Version = v succeeds.
/// </summary>
public class RoomInventory
{
    private RoomInventory()
    {
        // Used by EF Core.
    }

    public RoomInventory(int roomTypeId, DateOnly date)
    {
        RoomTypeId = roomTypeId;
        Date = date;
    }

    public int RoomTypeId { get; private set; }

    public DateOnly Date { get; private set; }

    public int Booked { get; private set; }

    public int Version { get; private set; }

    public void Reserve(int sellableRooms)
    {
        if (Booked >= sellableRooms)
        {
            throw new DomainException(ErrorCodes.NoAvailability, $"No rooms of this type are left on {Date:yyyy-MM-dd}.");
        }

        Booked++;
        Version++;
    }

    public void Release()
    {
        if (Booked > 0)
        {
            Booked--;
        }

        Version++;
    }
}
