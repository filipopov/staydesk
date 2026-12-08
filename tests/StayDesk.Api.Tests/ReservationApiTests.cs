using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StayDesk.Api.Contracts;
using StayDesk.Domain.Reservations;
using StayDesk.Domain.Rooms;
using StayDesk.Infrastructure.Persistence;

namespace StayDesk.Api.Tests;

[Collection(MySqlCollection.Name)]
public sealed class ReservationApiTests(MySqlFixture mysql) : IAsyncLifetime
{
    private static readonly DateOnly Today = StayDeskFactory.Today;
    private StayDeskFactory factory = null!;
    private HttpClient client = null!;

    public Task InitializeAsync()
    {
        factory = new StayDeskFactory(mysql);
        client = factory.CreateClient();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await factory.DisposeAsync();

    [Fact]
    public async Task Availability_drops_as_rooms_are_booked()
    {
        var typeId = await factory.AddRoomTypeAsync("STD", rooms: 2);

        Assert.Equal(2, await AvailableAsync(typeId, Today, Today.AddDays(2)));
        var created = await BookAsync(typeId, Today, Today.AddDays(2), "first@example.com");
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        Assert.Equal(1, await AvailableAsync(typeId, Today, Today.AddDays(2)));
        Assert.Equal(1, await AvailableAsync(typeId, Today.AddDays(1), Today.AddDays(3)));
        Assert.Equal(2, await AvailableAsync(typeId, Today.AddDays(2), Today.AddDays(3)));
    }

    [Fact]
    public async Task Concurrent_bookings_for_the_last_rooms_never_oversell()
    {
        var typeId = await factory.AddRoomTypeAsync("STD", rooms: 2);

        var attempts = Enumerable.Range(1, 10)
            .Select(i => BookAsync(typeId, Today.AddDays(5), Today.AddDays(8), $"guest{i}@example.com"));
        var responses = await Task.WhenAll(attempts);

        Assert.Equal(2, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(8, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StayDeskDbContext>();
        var nights = await db.Inventory.Where(i => i.RoomTypeId == typeId).ToListAsync();
        Assert.Equal(3, nights.Count);
        Assert.All(nights, n => Assert.Equal(2, n.Booked));
    }

    [Fact]
    public async Task Front_desk_flow_books_checks_in_and_checks_out()
    {
        var typeId = await factory.AddRoomTypeAsync("DLX", rooms: 1);
        var booked = await factory.ReadAsync<ReservationDto>(await BookAsync(typeId, Today, Today.AddDays(2), "flow@example.com"));

        var checkedIn = await factory.ReadAsync<ReservationDto>(
            await client.PostAsJsonAsync($"/api/reservations/{booked.Id}/check-in", new CheckInRequest(null)));
        Assert.Equal(ReservationStatus.CheckedIn, checkedIn.Status);
        Assert.Equal("DLX1", checkedIn.RoomNumber);

        var checkedOut = await factory.ReadAsync<ReservationDto>(
            await client.PostAsync($"/api/reservations/{booked.Id}/check-out", null));
        Assert.Equal(ReservationStatus.CheckedOut, checkedOut.Status);

        var rooms = await client.GetFromJsonAsync<List<RoomDto>>("/api/rooms", StayDeskFactory.Json);
        Assert.Equal(HousekeepingStatus.Dirty, rooms!.Single().Housekeeping);

        // Leaving on the arrival day frees both nights again.
        Assert.Equal(1, await AvailableAsync(typeId, Today, Today.AddDays(2)));
    }

    [Fact]
    public async Task Cancelling_releases_the_nights()
    {
        var typeId = await factory.AddRoomTypeAsync("FAM", rooms: 1, capacity: 4);
        var booked = await factory.ReadAsync<ReservationDto>(await BookAsync(typeId, Today.AddDays(1), Today.AddDays(3), "cancel@example.com"));
        Assert.Equal(0, await AvailableAsync(typeId, Today.AddDays(1), Today.AddDays(3)));

        var cancelled = await client.PostAsync($"/api/reservations/{booked.Id}/cancel", null);

        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        Assert.Equal(1, await AvailableAsync(typeId, Today.AddDays(1), Today.AddDays(3)));
    }

    [Fact]
    public async Task Taking_a_room_out_of_order_is_refused_when_it_would_oversell()
    {
        var typeId = await factory.AddRoomTypeAsync("STD", rooms: 1);
        await BookAsync(typeId, Today.AddDays(1), Today.AddDays(2), "busy@example.com");
        var room = (await client.GetFromJsonAsync<List<RoomDto>>("/api/rooms", StayDeskFactory.Json))!.Single();

        var response = await client.PutAsJsonAsync($"/api/rooms/{room.Id}/housekeeping", new { status = "OutOfOrder" });

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "would_oversell");
    }

    [Fact]
    public async Task Broken_rules_and_bad_input_return_problem_details()
    {
        var typeId = await factory.AddRoomTypeAsync("STD", rooms: 1);

        await AssertProblemAsync(await client.GetAsync("/api/reservations/999"), HttpStatusCode.NotFound, "not_found");
        await AssertProblemAsync(await BookAsync(typeId, Today.AddDays(-1), Today.AddDays(1), "past@example.com"), HttpStatusCode.UnprocessableEntity, "arrival_in_past");
        await AssertProblemAsync(await BookAsync(typeId, Today, Today.AddDays(1), "big@example.com", adults: 3), HttpStatusCode.UnprocessableEntity, "capacity_exceeded");

        var invalidEmail = await BookAsync(typeId, Today, Today.AddDays(1), "not-an-email");
        Assert.Equal(HttpStatusCode.BadRequest, invalidEmail.StatusCode);
    }

    private Task<HttpResponseMessage> BookAsync(int typeId, DateOnly arrival, DateOnly departure, string email, int adults = 2) =>
        client.PostAsJsonAsync("/api/reservations", new CreateReservationRequest(
            typeId, arrival, departure, adults, new GuestRequest("Test", "Guest", email, null)));

    private async Task<int> AvailableAsync(int typeId, DateOnly arrival, DateOnly departure)
    {
        var results = await client.GetFromJsonAsync<List<AvailabilityDto>>(
            $"/api/availability?arrival={arrival:yyyy-MM-dd}&departure={departure:yyyy-MM-dd}&adults=1", StayDeskFactory.Json);
        return results!.Single(r => r.RoomTypeId == typeId).AvailableRooms;
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(code, body.RootElement.GetProperty("code").GetString());
    }
}
