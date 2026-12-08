using Microsoft.AspNetCore.Mvc;
using StayDesk.Api.Contracts;
using StayDesk.Application.Availability;
using StayDesk.Application.Dashboard;
using StayDesk.Application.Rooms;
using StayDesk.Domain.Reservations;

namespace StayDesk.Api.Controllers;

[ApiController]
[Route("api")]
public sealed class HotelController(AvailabilityService availability, RoomService rooms, DashboardService dashboard) : ControllerBase
{
    [HttpGet("room-types")]
    public async Task<IEnumerable<RoomTypeDto>> RoomTypes(CancellationToken ct) =>
        (await rooms.ListRoomTypesAsync(ct)).Select(RoomTypeDto.From);

    [HttpGet("availability")]
    public async Task<IEnumerable<AvailabilityDto>> Availability(
        [FromQuery] DateOnly arrival,
        [FromQuery] DateOnly departure,
        [FromQuery] int adults = 1,
        CancellationToken ct = default)
    {
        var results = await availability.SearchAsync(new StayDates(arrival, departure), adults, ct);
        return results.Select(AvailabilityDto.From);
    }

    [HttpGet("rooms")]
    public async Task<IEnumerable<RoomDto>> Rooms(CancellationToken ct) =>
        (await rooms.ListRoomsAsync(ct)).Select(RoomDto.From);

    [HttpPut("rooms/{id:int}/housekeeping")]
    public async Task<IActionResult> SetHousekeeping(int id, HousekeepingRequest request, CancellationToken ct)
    {
        await rooms.SetHousekeepingAsync(id, request.Status!.Value, ct);
        return NoContent();
    }

    [HttpGet("dashboard/today")]
    public async Task<DashboardDto> Today(CancellationToken ct) => DashboardDto.From(await dashboard.TodayAsync(ct));
}
