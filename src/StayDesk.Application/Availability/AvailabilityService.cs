using Microsoft.EntityFrameworkCore;
using StayDesk.Application.Abstractions;
using StayDesk.Domain.Reservations;
using StayDesk.Domain.Rooms;

namespace StayDesk.Application.Availability;

public sealed record RoomTypeAvailability(
    int RoomTypeId,
    string Code,
    string Name,
    int Capacity,
    decimal NightlyRate,
    int Nights,
    decimal TotalAmount,
    int AvailableRooms);

public sealed class AvailabilityService(IStayDeskDb db)
{
    /// <summary>
    /// Rooms of a type are available for a stay if every night has a free room, so availability is
    /// sellable rooms minus the busiest night's bookings.
    /// </summary>
    public async Task<IReadOnlyList<RoomTypeAvailability>> SearchAsync(StayDates stay, int adults, CancellationToken ct)
    {
        var roomTypes = await db.RoomTypes.AsNoTracking()
            .Where(t => t.Capacity >= adults)
            .Select(t => new
            {
                t.Id,
                t.Code,
                t.Name,
                t.Capacity,
                t.BaseRate,
                Sellable = t.Rooms.Count(r => r.Housekeeping != HousekeepingStatus.OutOfOrder),
            })
            .ToListAsync(ct);

        var bookedPerNight = await db.Inventory.AsNoTracking()
            .Where(i => i.Date >= stay.Arrival && i.Date < stay.Departure)
            .Select(i => new { i.RoomTypeId, i.Booked })
            .ToListAsync(ct);

        return roomTypes
            .Select(t =>
            {
                var busiestNight = bookedPerNight
                    .Where(b => b.RoomTypeId == t.Id)
                    .Select(b => b.Booked)
                    .DefaultIfEmpty(0)
                    .Max();

                return new RoomTypeAvailability(
                    t.Id,
                    t.Code,
                    t.Name,
                    t.Capacity,
                    t.BaseRate,
                    stay.Nights,
                    t.BaseRate * stay.Nights,
                    Math.Max(0, t.Sellable - busiestNight));
            })
            .OrderBy(a => a.NightlyRate)
            .ToList();
    }
}
