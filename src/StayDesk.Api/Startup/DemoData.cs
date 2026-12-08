using Microsoft.EntityFrameworkCore;
using StayDesk.Application.Abstractions;
using StayDesk.Domain.Guests;
using StayDesk.Domain.Inventory;
using StayDesk.Domain.Reservations;
using StayDesk.Domain.Rooms;
using StayDesk.Infrastructure.Persistence;

namespace StayDesk.Api.Startup;

/// <summary>
/// A small, made-up hotel relative to today: guests in house, arrivals and departures today,
/// and future bookings, so the dashboard has something to show on first start.
/// </summary>
public static class DemoData
{
    public static async Task SeedAsync(StayDeskDbContext db, TimeProvider clock)
    {
        if (await db.RoomTypes.AnyAsync())
        {
            return;
        }

        var standard = new RoomType("STD", "Standard Queen", 2, 129m);
        var deluxe = new RoomType("DLX", "Deluxe King", 2, 169m);
        var family = new RoomType("FAM", "Family Suite", 4, 239m);
        db.RoomTypes.AddRange(standard, deluxe, family);

        var rooms = new List<Room>();
        rooms.AddRange(Enumerable.Range(1, 8).Select(i => new Room($"10{i}", standard)));
        rooms.AddRange(Enumerable.Range(1, 5).Select(i => new Room($"20{i}", deluxe)));
        rooms.AddRange(Enumerable.Range(1, 3).Select(i => new Room($"30{i}", family)));
        db.Rooms.AddRange(rooms);
        await db.SaveChangesAsync();

        var today = clock.Today();
        var inventory = new Dictionary<(int, DateOnly), RoomInventory>();
        var counter = 0;

        Reservation Book(string first, string last, RoomType type, int fromToday, int nights, int adults)
        {
            var stay = new StayDates(today.AddDays(fromToday), today.AddDays(fromToday + nights));
            foreach (var night in stay.EachNight())
            {
                if (!inventory.TryGetValue((type.Id, night), out var row))
                {
                    row = new RoomInventory(type.Id, night);
                    inventory[(type.Id, night)] = row;
                    db.Inventory.Add(row);
                }

                row.Reserve(type.Rooms.Count);
            }

            var guest = new Guest(first, last, $"{first}.{last}".ToLowerInvariant().Replace("'", string.Empty) + "@example.com", null);
            var reservation = new Reservation($"SD-DEMO{++counter:00}", guest, type, stay, adults, clock.GetUtcNow());
            db.Reservations.Add(reservation);
            return reservation;
        }

        Room RoomNumber(string number) => rooms.Single(r => r.Number == number);

        // In house, leaving later this week.
        Book("Ana", "Petrova", standard, -2, 4, 2).CheckIn(RoomNumber("101"), today.AddDays(-2));
        Book("Marco", "Rossi", deluxe, -1, 3, 1).CheckIn(RoomNumber("201"), today.AddDays(-1));
        Book("Yuki", "Tanaka", family, -3, 5, 4).CheckIn(RoomNumber("301"), today.AddDays(-3));

        // In house, departing today.
        Book("Sarah", "Johnson", standard, -2, 2, 2).CheckIn(RoomNumber("102"), today.AddDays(-2));
        Book("Liam", "O'Brien", deluxe, -3, 3, 2).CheckIn(RoomNumber("202"), today.AddDays(-3));

        // Arriving today.
        Book("Elena", "Novak", standard, 0, 2, 2);
        Book("David", "Cohen", deluxe, 0, 1, 1);
        Book("Priya", "Sharma", family, 0, 3, 3);

        // Future bookings.
        Book("Tom", "Becker", standard, 3, 2, 1);
        Book("Lucia", "Garcia", deluxe, 5, 4, 2);
        Book("Noah", "Williams", family, 7, 2, 4);

        // Housekeeping is mid-shift: rooms from this morning's departures are not cleaned yet.
        RoomNumber("104").SetHousekeeping(HousekeepingStatus.Dirty);
        RoomNumber("203").SetHousekeeping(HousekeepingStatus.Dirty);
        RoomNumber("108").SetHousekeeping(HousekeepingStatus.OutOfOrder);

        await db.SaveChangesAsync();
    }
}
