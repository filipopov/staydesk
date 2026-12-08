using Microsoft.AspNetCore.Mvc;
using StayDesk.Api.Contracts;
using StayDesk.Application.Reservations;
using StayDesk.Domain.Reservations;

namespace StayDesk.Api.Controllers;

[ApiController]
[Route("api/reservations")]
public sealed class ReservationsController(ReservationService reservations) : ControllerBase
{
    [HttpGet]
    public async Task<IEnumerable<ReservationDto>> List(
        [FromQuery] ReservationStatus? status,
        [FromQuery] DateOnly? date,
        [FromQuery] string? search,
        CancellationToken ct)
    {
        var found = await reservations.ListAsync(new ReservationQuery(status, date, search), ct);
        return found.Select(ReservationDto.From);
    }

    [HttpGet("{id:int}")]
    public async Task<ReservationDto> Get(int id, CancellationToken ct) =>
        ReservationDto.From(await reservations.GetAsync(id, ct));

    [HttpPost]
    [ProducesResponseType<ReservationDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<ReservationDto>> Create(CreateReservationRequest request, CancellationToken ct)
    {
        var command = new CreateReservationCommand(
            request.RoomTypeId,
            request.Arrival,
            request.Departure,
            request.Adults,
            new GuestDetails(request.Guest.FirstName, request.Guest.LastName, request.Guest.Email, request.Guest.Phone));

        var reservation = await reservations.CreateAsync(command, ct);
        return CreatedAtAction(nameof(Get), new { id = reservation.Id }, ReservationDto.From(reservation));
    }

    [HttpPost("{id:int}/cancel")]
    public async Task<ReservationDto> Cancel(int id, CancellationToken ct) =>
        ReservationDto.From(await reservations.CancelAsync(id, ct));

    [HttpPost("{id:int}/check-in")]
    public async Task<ReservationDto> CheckIn(int id, CheckInRequest? request, CancellationToken ct) =>
        ReservationDto.From(await reservations.CheckInAsync(id, request?.RoomId, ct));

    [HttpPost("{id:int}/check-out")]
    public async Task<ReservationDto> CheckOut(int id, CancellationToken ct) =>
        ReservationDto.From(await reservations.CheckOutAsync(id, ct));
}
