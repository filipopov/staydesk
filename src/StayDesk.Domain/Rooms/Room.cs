namespace StayDesk.Domain.Rooms;

public enum HousekeepingStatus
{
    Clean,
    Dirty,
    OutOfOrder,
}

public class Room
{
    private Room()
    {
        // Used by EF Core.
    }

    public Room(string number, RoomType roomType)
    {
        Number = number;
        RoomType = roomType;
        RoomTypeId = roomType.Id;
        Housekeeping = HousekeepingStatus.Clean;
    }

    public int Id { get; private set; }

    public string Number { get; private set; } = null!;

    public int RoomTypeId { get; private set; }

    public RoomType RoomType { get; private set; } = null!;

    public HousekeepingStatus Housekeeping { get; private set; }

    /// <summary>An out-of-order room cannot be sold, so it does not count toward inventory.</summary>
    public bool IsSellable => Housekeeping != HousekeepingStatus.OutOfOrder;

    public void SetHousekeeping(HousekeepingStatus status) => Housekeeping = status;
}
