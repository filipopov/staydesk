using System.ComponentModel;
using System.Globalization;
using StayDesk.Application.Availability;
using StayDesk.Application.Dashboard;
using StayDesk.Application.Reservations;
using StayDesk.Domain.Common;
using StayDesk.Domain.Reservations;

namespace StayDesk.Application.Assistant;

/// <summary>
/// The functions the language model may call. Each one goes through the same use cases as the REST API,
/// so the model can never bypass a hotel rule. Errors are returned to the model as text it can explain.
/// </summary>
public sealed class AssistantTools(
    AvailabilityService availability,
    ReservationService reservations,
    DashboardService dashboard)
{
    [Description("Search which room types are free for a stay, with nightly rate and total price.")]
    public Task<object> SearchAvailability(
        [Description("Arrival date, yyyy-MM-dd")] string arrival,
        [Description("Departure (check-out) date, yyyy-MM-dd")] string departure,
        [Description("Number of adults")] int adults,
        CancellationToken ct) => Guarded(async () =>
    {
        var stay = new StayDates(ParseDate(arrival), ParseDate(departure));
        var results = await availability.SearchAsync(stay, adults, ct);
        return results.Select(r => new
        {
            roomTypeId = r.RoomTypeId,
            r.Name,
            r.Capacity,
            nightlyRate = r.NightlyRate,
            r.Nights,
            totalPrice = r.TotalAmount,
            roomsLeft = r.AvailableRooms,
        });
    });

    [Description("Today's front-desk overview: occupancy, arrivals, departures and housekeeping.")]
    public Task<object> GetTodayOverview(CancellationToken ct) => Guarded(async () =>
    {
        var today = await dashboard.TodayAsync(ct);
        return new
        {
            date = today.Date,
            today.OccupancyPercent,
            today.InHouse,
            today.SellableRooms,
            today.DirtyRooms,
            today.OutOfOrderRooms,
            arrivals = today.Arrivals.Select(Summary),
            departures = today.Departures.Select(Summary),
        };
    });

    [Description("Find reservations by guest name, email or confirmation code.")]
    public Task<object> FindReservations(
        [Description("Part of a guest name, an email or a confirmation code")] string search,
        CancellationToken ct) => Guarded(async () =>
    {
        var found = await reservations.ListAsync(new ReservationQuery(Search: search), ct);
        return found.Take(10).Select(Summary);
    });

    [Description("Create a reservation. Only call this after the user has confirmed the room type, dates, price and guest details.")]
    public Task<object> CreateReservation(
        [Description("roomTypeId from SearchAvailability")] int roomTypeId,
        [Description("Arrival date, yyyy-MM-dd")] string arrival,
        [Description("Departure (check-out) date, yyyy-MM-dd")] string departure,
        [Description("Number of adults")] int adults,
        [Description("Guest first name")] string firstName,
        [Description("Guest last name")] string lastName,
        [Description("Guest email")] string email,
        [Description("Guest phone, optional")] string? phone,
        CancellationToken ct) => Guarded(async () =>
    {
        var command = new CreateReservationCommand(
            roomTypeId,
            ParseDate(arrival),
            ParseDate(departure),
            adults,
            new GuestDetails(firstName, lastName, email, phone));
        var reservation = await reservations.CreateAsync(command, ct);
        return Summary(reservation);
    });

    private static object Summary(Reservation r) => new
    {
        r.Id,
        r.ConfirmationCode,
        guest = r.Guest.FullName,
        roomType = r.RoomType.Name,
        room = r.Room?.Number,
        r.Arrival,
        r.Departure,
        r.Adults,
        status = r.Status.ToString(),
        total = r.TotalAmount,
    };

    private static DateOnly ParseDate(string value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : throw new DomainException(ErrorCodes.InvalidDates, $"'{value}' is not a yyyy-MM-dd date.");

    private static async Task<object> Guarded<T>(Func<Task<T>> action)
    {
        try
        {
            return (await action())!;
        }
        catch (DomainException ex)
        {
            // A broken hotel rule is an answer, not a crash: hand it to the model so it can tell the user.
            return new { error = ex.Code, message = ex.Message };
        }
    }
}
