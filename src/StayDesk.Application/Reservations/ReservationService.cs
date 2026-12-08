using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StayDesk.Application.Abstractions;
using StayDesk.Domain.Common;
using StayDesk.Domain.Guests;
using StayDesk.Domain.Inventory;
using StayDesk.Domain.Reservations;
using StayDesk.Domain.Rooms;

namespace StayDesk.Application.Reservations;

public sealed record GuestDetails(string FirstName, string LastName, string Email, string? Phone);

public sealed record CreateReservationCommand(int RoomTypeId, DateOnly Arrival, DateOnly Departure, int Adults, GuestDetails Guest);

public sealed record ReservationQuery(ReservationStatus? Status = null, DateOnly? Date = null, string? Search = null);

public sealed class ReservationService(IStayDeskDb db, TimeProvider clock, ILogger<ReservationService> logger)
{
    private const int MaxAttempts = 3;
    private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public Task<Reservation> CreateAsync(CreateReservationCommand command, CancellationToken ct)
    {
        var stay = new StayDates(command.Arrival, command.Departure);
        if (stay.Arrival < clock.Today())
        {
            throw new DomainException(ErrorCodes.ArrivalInPast, "Arrival cannot be in the past.");
        }

        return WithInventoryRetry(() => TryCreateAsync(command, stay, ct));
    }

    public Task<Reservation> CancelAsync(int id, CancellationToken ct) => WithInventoryRetry(async () =>
    {
        var reservation = await LoadAsync(id, ct);
        var releasedNights = reservation.Cancel();
        await ReleaseAsync(reservation.RoomTypeId, releasedNights, ct);
        await db.SaveChangesAsync(ct);
        return reservation;
    });

    public async Task<Reservation> CheckInAsync(int id, int? roomId, CancellationToken ct)
    {
        var reservation = await LoadAsync(id, ct);
        var occupiedRoomIds = await OccupiedRoomIdsAsync(ct);

        Room room;
        if (roomId is { } requestedId)
        {
            room = await db.Rooms.FirstOrDefaultAsync(r => r.Id == requestedId, ct)
                ?? throw new NotFoundException("Room", requestedId);
            if (occupiedRoomIds.Contains(room.Id))
            {
                throw new DomainException(ErrorCodes.RoomOccupied, $"Room {room.Number} is occupied.");
            }
        }
        else
        {
            room = await db.Rooms
                .Where(r => r.RoomTypeId == reservation.RoomTypeId
                    && r.Housekeeping == HousekeepingStatus.Clean
                    && !occupiedRoomIds.Contains(r.Id))
                .OrderBy(r => r.Number)
                .FirstOrDefaultAsync(ct)
                ?? throw new DomainException(ErrorCodes.NoCleanRoom, $"No clean, vacant {reservation.RoomType.Name} room is ready.");
        }

        reservation.CheckIn(room, clock.Today());
        await db.SaveChangesAsync(ct);
        return reservation;
    }

    public Task<Reservation> CheckOutAsync(int id, CancellationToken ct) => WithInventoryRetry(async () =>
    {
        var reservation = await LoadAsync(id, ct);
        var unusedNights = reservation.CheckOut(clock.Today());
        await ReleaseAsync(reservation.RoomTypeId, unusedNights, ct);
        await db.SaveChangesAsync(ct);
        return reservation;
    });

    public async Task<Reservation> GetAsync(int id, CancellationToken ct) => await LoadAsync(id, ct, tracking: false);

    public async Task<IReadOnlyList<Reservation>> ListAsync(ReservationQuery query, CancellationToken ct)
    {
        var reservations = db.Reservations.AsNoTracking()
            .Include(r => r.Guest)
            .Include(r => r.RoomType)
            .Include(r => r.Room)
            .AsQueryable();

        if (query.Status is { } status)
        {
            reservations = reservations.Where(r => r.Status == status);
        }

        if (query.Date is { } date)
        {
            // Everyone touching that date: arriving, staying over, or departing.
            reservations = reservations.Where(r => r.Arrival <= date && r.Departure >= date);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            reservations = reservations.Where(r =>
                r.ConfirmationCode.ToLower().Contains(term)
                || r.Guest.LastName.ToLower().Contains(term)
                || r.Guest.FirstName.ToLower().Contains(term)
                || r.Guest.Email.Contains(term));
        }

        return await reservations
            .OrderBy(r => r.Arrival)
            .ThenBy(r => r.Id)
            .Take(200)
            .ToListAsync(ct);
    }

    private async Task<Reservation> TryCreateAsync(CreateReservationCommand command, StayDates stay, CancellationToken ct)
    {
        var roomType = await db.RoomTypes.FirstOrDefaultAsync(t => t.Id == command.RoomTypeId, ct)
            ?? throw new NotFoundException("Room type", command.RoomTypeId);

        var sellableRooms = await db.Rooms.CountAsync(
            r => r.RoomTypeId == roomType.Id && r.Housekeeping != HousekeepingStatus.OutOfOrder, ct);

        var inventory = await db.Inventory
            .Where(i => i.RoomTypeId == roomType.Id && i.Date >= stay.Arrival && i.Date < stay.Departure)
            .ToDictionaryAsync(i => i.Date, ct);

        foreach (var night in stay.EachNight())
        {
            if (!inventory.TryGetValue(night, out var row))
            {
                row = new RoomInventory(roomType.Id, night);
                db.Inventory.Add(row);
            }

            row.Reserve(sellableRooms);
        }

        var email = Guest.NormalizeEmail(command.Guest.Email);
        var guest = await db.Guests.FirstOrDefaultAsync(g => g.Email == email, ct)
            ?? new Guest(command.Guest.FirstName, command.Guest.LastName, email, command.Guest.Phone);

        var reservation = new Reservation(NewConfirmationCode(), guest, roomType, stay, command.Adults, clock.GetUtcNow());
        db.Reservations.Add(reservation);

        await db.SaveChangesAsync(ct);
        return reservation;
    }

    /// <summary>
    /// Inventory rows are guarded by an optimistic-concurrency token. When another booking changed or
    /// created the same rows between our read and our write, SaveChanges throws; we drop the stale
    /// state and run the whole operation again, which re-checks availability on fresh data.
    /// </summary>
    private async Task<T> WithInventoryRetry<T>(Func<Task<T>> operation)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await operation();
            }
            catch (DbUpdateException ex) when (attempt < MaxAttempts)
            {
                // Covers DbUpdateConcurrencyException (row changed) and a duplicate key on a night row
                // that a concurrent booking inserted first. After MaxAttempts the exception propagates.
                logger.LogInformation(ex, "Inventory conflict on attempt {Attempt}; retrying with fresh data", attempt);
                db.ClearTracking();
            }
        }
    }

    private async Task ReleaseAsync(int roomTypeId, IReadOnlyList<DateOnly> nights, CancellationToken ct)
    {
        if (nights.Count == 0)
        {
            return;
        }

        var first = nights.Min();
        var last = nights.Max();
        var rows = await db.Inventory
            .Where(i => i.RoomTypeId == roomTypeId && i.Date >= first && i.Date <= last)
            .ToListAsync(ct);

        foreach (var row in rows.Where(r => nights.Contains(r.Date)))
        {
            row.Release();
        }
    }

    private async Task<Reservation> LoadAsync(int id, CancellationToken ct, bool tracking = true)
    {
        var query = db.Reservations
            .Include(r => r.Guest)
            .Include(r => r.RoomType)
            .Include(r => r.Room)
            .AsQueryable();

        if (!tracking)
        {
            query = query.AsNoTracking();
        }

        return await query.FirstOrDefaultAsync(r => r.Id == id, ct)
            ?? throw new NotFoundException("Reservation", id);
    }

    private async Task<List<int>> OccupiedRoomIdsAsync(CancellationToken ct) =>
        await db.Reservations
            .Where(r => r.Status == ReservationStatus.CheckedIn && r.RoomId != null)
            .Select(r => r.RoomId!.Value)
            .ToListAsync(ct);

    private static string NewConfirmationCode() => "SD-" + RandomNumberGenerator.GetString(CodeAlphabet, 6);
}
