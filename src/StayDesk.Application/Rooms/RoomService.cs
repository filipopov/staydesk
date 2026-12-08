using Microsoft.EntityFrameworkCore;
using StayDesk.Application.Abstractions;
using StayDesk.Domain.Common;
using StayDesk.Domain.Reservations;
using StayDesk.Domain.Rooms;

namespace StayDesk.Application.Rooms;

public sealed record RoomStatus(Room Room, Reservation? Occupant);

public sealed class RoomService(IStayDeskDb db, TimeProvider clock)
{
    public async Task<IReadOnlyList<RoomType>> ListRoomTypesAsync(CancellationToken ct) =>
        await db.RoomTypes.AsNoTracking().Include(t => t.Rooms).OrderBy(t => t.BaseRate).ToListAsync(ct);

    public async Task<IReadOnlyList<RoomStatus>> ListRoomsAsync(CancellationToken ct)
    {
        var rooms = await db.Rooms.AsNoTracking().Include(r => r.RoomType).OrderBy(r => r.Number).ToListAsync(ct);
        var occupants = await db.Reservations.AsNoTracking()
            .Include(r => r.Guest)
            .Where(r => r.Status == ReservationStatus.CheckedIn && r.RoomId != null)
            .ToListAsync(ct);

        return rooms
            .Select(room => new RoomStatus(room, occupants.FirstOrDefault(o => o.RoomId == room.Id)))
            .ToList();
    }

    public async Task<Room> SetHousekeepingAsync(int roomId, HousekeepingStatus status, CancellationToken ct)
    {
        var room = await db.Rooms.Include(r => r.RoomType).FirstOrDefaultAsync(r => r.Id == roomId, ct)
            ?? throw new NotFoundException("Room", roomId);

        if (status == HousekeepingStatus.OutOfOrder && room.IsSellable)
        {
            await EnsureCanTakeOutOfOrderAsync(room, ct);
        }

        room.SetHousekeeping(status);
        await db.SaveChangesAsync(ct);
        return room;
    }

    private async Task EnsureCanTakeOutOfOrderAsync(Room room, CancellationToken ct)
    {
        var occupied = await db.Reservations.AnyAsync(r => r.RoomId == room.Id && r.Status == ReservationStatus.CheckedIn, ct);
        if (occupied)
        {
            throw new DomainException(ErrorCodes.RoomOccupied, $"Room {room.Number} is occupied; check the guest out or move them first.");
        }

        // One room fewer must still cover every night already sold, or we would oversell.
        var sellableAfter = await db.Rooms.CountAsync(
            r => r.RoomTypeId == room.RoomTypeId && r.Housekeeping != HousekeepingStatus.OutOfOrder && r.Id != room.Id, ct);
        var today = clock.Today();
        var busiestNight = await db.Inventory
            .Where(i => i.RoomTypeId == room.RoomTypeId && i.Date >= today)
            .Select(i => (int?)i.Booked)
            .MaxAsync(ct) ?? 0;

        if (busiestNight > sellableAfter)
        {
            throw new DomainException(
                ErrorCodes.WouldOversell,
                $"Taking room {room.Number} out of order would oversell {room.RoomType.Name}: {busiestNight} booked on the busiest night, {sellableAfter} rooms left.");
        }
    }
}
