using Microsoft.EntityFrameworkCore;
using StayDesk.Domain.Guests;
using StayDesk.Domain.Inventory;
using StayDesk.Domain.Reservations;
using StayDesk.Domain.Rooms;

namespace StayDesk.Application.Abstractions;

/// <summary>
/// The port the use cases need from persistence. Infrastructure's DbContext implements it, so the
/// application layer never references the MySQL provider.
/// </summary>
public interface IStayDeskDb
{
    DbSet<RoomType> RoomTypes { get; }

    DbSet<Room> Rooms { get; }

    DbSet<Guest> Guests { get; }

    DbSet<Reservation> Reservations { get; }

    DbSet<RoomInventory> Inventory { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>Forgets every tracked entity, so a retry reads fresh rows.</summary>
    void ClearTracking();
}
