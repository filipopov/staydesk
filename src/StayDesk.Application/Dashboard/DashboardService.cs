using Microsoft.EntityFrameworkCore;
using StayDesk.Application.Abstractions;
using StayDesk.Domain.Reservations;
using StayDesk.Domain.Rooms;

namespace StayDesk.Application.Dashboard;

public sealed record TodayOverview(
    DateOnly Date,
    int SellableRooms,
    int InHouse,
    double OccupancyPercent,
    int DirtyRooms,
    int OutOfOrderRooms,
    IReadOnlyList<Reservation> Arrivals,
    IReadOnlyList<Reservation> Departures);

public sealed class DashboardService(IStayDeskDb db, TimeProvider clock)
{
    public async Task<TodayOverview> TodayAsync(CancellationToken ct)
    {
        var today = clock.Today();

        var housekeeping = await db.Rooms.AsNoTracking()
            .GroupBy(r => r.Housekeeping)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);
        int Count(HousekeepingStatus s) => housekeeping.FirstOrDefault(h => h.Status == s)?.Count ?? 0;

        var sellable = Count(HousekeepingStatus.Clean) + Count(HousekeepingStatus.Dirty);
        var inHouse = await db.Reservations.CountAsync(r => r.Status == ReservationStatus.CheckedIn, ct);

        var withDetails = db.Reservations.AsNoTracking()
            .Include(r => r.Guest)
            .Include(r => r.RoomType)
            .Include(r => r.Room);

        var arrivals = await withDetails
            .Where(r => r.Status == ReservationStatus.Booked && r.Arrival == today)
            .OrderBy(r => r.Guest.LastName)
            .ToListAsync(ct);

        // Includes overdue departures, which the front desk must chase.
        var departures = await withDetails
            .Where(r => r.Status == ReservationStatus.CheckedIn && r.Departure <= today)
            .OrderBy(r => r.Departure)
            .ToListAsync(ct);

        var occupancy = sellable == 0 ? 0 : Math.Round(inHouse * 100.0 / sellable, 1);

        return new TodayOverview(
            today,
            sellable,
            inHouse,
            occupancy,
            Count(HousekeepingStatus.Dirty),
            Count(HousekeepingStatus.OutOfOrder),
            arrivals,
            departures);
    }
}
