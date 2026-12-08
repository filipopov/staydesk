using System.ComponentModel.DataAnnotations;
using StayDesk.Application.Availability;
using StayDesk.Application.Dashboard;
using StayDesk.Application.Rooms;
using StayDesk.Domain.Reservations;
using StayDesk.Domain.Rooms;

namespace StayDesk.Api.Contracts;

// Responses: flat records mapped from domain objects, so entities never leak into the API contract.

public sealed record RoomTypeDto(int Id, string Code, string Name, int Capacity, decimal BaseRate, int Rooms)
{
    public static RoomTypeDto From(RoomType t) => new(t.Id, t.Code, t.Name, t.Capacity, t.BaseRate, t.Rooms.Count);
}

public sealed record AvailabilityDto(int RoomTypeId, string Code, string Name, int Capacity, decimal NightlyRate, int Nights, decimal TotalAmount, int AvailableRooms)
{
    public static AvailabilityDto From(RoomTypeAvailability a) =>
        new(a.RoomTypeId, a.Code, a.Name, a.Capacity, a.NightlyRate, a.Nights, a.TotalAmount, a.AvailableRooms);
}

public sealed record GuestDto(int Id, string FirstName, string LastName, string Email, string? Phone);

public sealed record ReservationDto(
    int Id,
    string ConfirmationCode,
    GuestDto Guest,
    int RoomTypeId,
    string RoomTypeName,
    string? RoomNumber,
    DateOnly Arrival,
    DateOnly Departure,
    int Nights,
    int Adults,
    ReservationStatus Status,
    decimal TotalAmount,
    DateTimeOffset CreatedAt)
{
    public static ReservationDto From(Reservation r) => new(
        r.Id,
        r.ConfirmationCode,
        new GuestDto(r.Guest.Id, r.Guest.FirstName, r.Guest.LastName, r.Guest.Email, r.Guest.Phone),
        r.RoomTypeId,
        r.RoomType.Name,
        r.Room?.Number,
        r.Arrival,
        r.Departure,
        r.Stay.Nights,
        r.Adults,
        r.Status,
        r.TotalAmount,
        r.CreatedAt);
}

public sealed record RoomDto(int Id, string Number, int RoomTypeId, string RoomTypeCode, HousekeepingStatus Housekeeping, string? OccupiedBy, int? ReservationId)
{
    public static RoomDto From(RoomStatus s) => new(
        s.Room.Id,
        s.Room.Number,
        s.Room.RoomTypeId,
        s.Room.RoomType.Code,
        s.Room.Housekeeping,
        s.Occupant?.Guest.FullName,
        s.Occupant?.Id);
}

public sealed record DashboardDto(
    DateOnly Date,
    int SellableRooms,
    int InHouse,
    double OccupancyPercent,
    int DirtyRooms,
    int OutOfOrderRooms,
    IReadOnlyList<ReservationDto> Arrivals,
    IReadOnlyList<ReservationDto> Departures)
{
    public static DashboardDto From(TodayOverview o) => new(
        o.Date,
        o.SellableRooms,
        o.InHouse,
        o.OccupancyPercent,
        o.DirtyRooms,
        o.OutOfOrderRooms,
        o.Arrivals.Select(ReservationDto.From).ToList(),
        o.Departures.Select(ReservationDto.From).ToList());
}

// Requests: validated by [ApiController] before the action runs; failures return 400 ValidationProblemDetails.

public sealed record GuestRequest(
    [Required, StringLength(100)] string FirstName,
    [Required, StringLength(100)] string LastName,
    [Required, EmailAddress, StringLength(200)] string Email,
    [StringLength(40)] string? Phone);

public sealed record CreateReservationRequest(
    [Range(1, int.MaxValue)] int RoomTypeId,
    DateOnly Arrival,
    DateOnly Departure,
    [Range(1, 10)] int Adults,
    [Required] GuestRequest Guest);

public sealed record CheckInRequest(int? RoomId);

public sealed record HousekeepingRequest([Required] HousekeepingStatus? Status);

public sealed record ChatTurnDto([Required, RegularExpression("user|assistant")] string Role, [Required, StringLength(4000)] string Content);

public sealed record ChatRequest([Required, MinLength(1)] IReadOnlyList<ChatTurnDto> Messages);

public sealed record ChatReply(string Reply);
