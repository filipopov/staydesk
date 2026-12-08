using StayDesk.Domain.Common;
using StayDesk.Domain.Reservations;

namespace StayDesk.Domain.Rooms;

/// <summary>What the hotel sells: guests book a room type; a concrete room is assigned at check-in.</summary>
public class RoomType
{
    private RoomType()
    {
        // Used by EF Core.
    }

    public RoomType(string code, string name, int capacity, decimal baseRate)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException(ErrorCodes.InvalidRoomType, "A room type needs a code and a name.");
        }

        if (capacity < 1 || baseRate <= 0)
        {
            throw new DomainException(ErrorCodes.InvalidRoomType, "Capacity and rate must be positive.");
        }

        Code = code.Trim().ToUpperInvariant();
        Name = name.Trim();
        Capacity = capacity;
        BaseRate = baseRate;
    }

    public int Id { get; private set; }

    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public int Capacity { get; private set; }

    public decimal BaseRate { get; private set; }

    public List<Room> Rooms { get; private set; } = [];

    public decimal PriceFor(StayDates stay) => BaseRate * stay.Nights;
}
