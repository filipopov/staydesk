namespace StayDesk.Domain.Common;

/// <summary>A hotel rule was broken. <see cref="Code"/> is a stable, machine-readable reason.</summary>
public class DomainException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

public sealed class NotFoundException(string entity, object key)
    : DomainException("not_found", $"{entity} '{key}' was not found.");

/// <summary>Stable error codes, shared by the domain and the API's problem responses.</summary>
public static class ErrorCodes
{
    public const string InvalidDates = "invalid_dates";
    public const string ArrivalInPast = "arrival_in_past";
    public const string CapacityExceeded = "capacity_exceeded";
    public const string InvalidGuest = "invalid_guest";
    public const string InvalidRoomType = "invalid_room_type";
    public const string NoAvailability = "no_availability";
    public const string InvalidState = "invalid_state";
    public const string OutsideStayDates = "outside_stay_dates";
    public const string WrongRoomType = "wrong_room_type";
    public const string RoomNotReady = "room_not_ready";
    public const string RoomOccupied = "room_occupied";
    public const string NoCleanRoom = "no_clean_room";
    public const string WouldOversell = "would_oversell";
}
