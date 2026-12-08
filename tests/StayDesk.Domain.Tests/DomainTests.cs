using StayDesk.Domain.Common;
using StayDesk.Domain.Guests;
using StayDesk.Domain.Inventory;
using StayDesk.Domain.Reservations;
using StayDesk.Domain.Rooms;

namespace StayDesk.Domain.Tests;

public class StayDatesTests
{
    private static readonly DateOnly Day = new(2027, 3, 10);

    [Fact]
    public void Counts_nights_and_excludes_the_departure_night()
    {
        var stay = new StayDates(Day, Day.AddDays(2));

        Assert.Equal(2, stay.Nights);
        Assert.Equal([Day, Day.AddDays(1)], stay.EachNight());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(31)]
    public void Rejects_empty_reversed_or_too_long_stays(int nights)
    {
        var ex = Assert.Throws<DomainException>(() => new StayDates(Day, Day.AddDays(nights)));
        Assert.Equal(ErrorCodes.InvalidDates, ex.Code);
    }
}

public class ReservationTests
{
    private static readonly DateOnly Arrival = new(2027, 3, 10);

    [Fact]
    public void Prices_the_stay_from_the_room_type_rate()
    {
        var reservation = NewReservation(nights: 3);

        Assert.Equal(3 * 129m, reservation.TotalAmount);
        Assert.Equal(ReservationStatus.Booked, reservation.Status);
    }

    [Fact]
    public void Rejects_more_adults_than_the_room_sleeps()
    {
        var type = Standard();
        var ex = Assert.Throws<DomainException>(() =>
            new Reservation("SD-1", Guest(), type, new StayDates(Arrival, Arrival.AddDays(1)), adults: 3, DateTimeOffset.UtcNow));

        Assert.Equal(ErrorCodes.CapacityExceeded, ex.Code);
    }

    [Fact]
    public void Check_in_assigns_a_clean_room_of_the_booked_type()
    {
        var reservation = NewReservation();
        var room = new Room("101", reservation.RoomType);

        reservation.CheckIn(room, Arrival);

        Assert.Equal(ReservationStatus.CheckedIn, reservation.Status);
        Assert.Same(room, reservation.Room);
    }

    [Fact]
    public void Check_in_refuses_a_dirty_room()
    {
        var reservation = NewReservation();
        var room = new Room("101", reservation.RoomType);
        room.SetHousekeeping(HousekeepingStatus.Dirty);

        var ex = Assert.Throws<DomainException>(() => reservation.CheckIn(room, Arrival));
        Assert.Equal(ErrorCodes.RoomNotReady, ex.Code);
    }

    [Fact]
    public void Check_in_refuses_dates_outside_the_stay()
    {
        var reservation = NewReservation();
        var room = new Room("101", reservation.RoomType);

        var ex = Assert.Throws<DomainException>(() => reservation.CheckIn(room, Arrival.AddDays(-1)));
        Assert.Equal(ErrorCodes.OutsideStayDates, ex.Code);
    }

    [Fact]
    public void Check_out_dirties_the_room_and_returns_unused_nights_of_an_early_departure()
    {
        var reservation = NewReservation(nights: 4);
        var room = new Room("101", reservation.RoomType);
        reservation.CheckIn(room, Arrival);

        var unused = reservation.CheckOut(Arrival.AddDays(1));

        Assert.Equal(ReservationStatus.CheckedOut, reservation.Status);
        Assert.Equal(HousekeepingStatus.Dirty, room.Housekeeping);
        Assert.Equal([Arrival.AddDays(1), Arrival.AddDays(2), Arrival.AddDays(3)], unused);
    }

    [Fact]
    public void Check_out_on_the_departure_day_returns_no_nights()
    {
        var reservation = NewReservation(nights: 2);
        reservation.CheckIn(new Room("101", reservation.RoomType), Arrival);

        Assert.Empty(reservation.CheckOut(Arrival.AddDays(2)));
    }

    [Fact]
    public void Cancel_returns_every_night_and_cannot_happen_twice()
    {
        var reservation = NewReservation(nights: 2);

        Assert.Equal(2, reservation.Cancel().Count);
        var ex = Assert.Throws<DomainException>(() => reservation.Cancel());
        Assert.Equal(ErrorCodes.InvalidState, ex.Code);
    }

    private static Reservation NewReservation(int nights = 2) =>
        new("SD-1", Guest(), Standard(), new StayDates(Arrival, Arrival.AddDays(nights)), adults: 2, DateTimeOffset.UtcNow);

    private static RoomType Standard() => new("STD", "Standard Queen", 2, 129m);

    private static Guest Guest() => new("Ana", "Petrova", " Ana@Example.com ", null);
}

public class RoomInventoryTests
{
    [Fact]
    public void Reserve_counts_up_to_the_sellable_rooms_then_refuses()
    {
        var row = new RoomInventory(1, new DateOnly(2027, 3, 10));

        row.Reserve(sellableRooms: 2);
        row.Reserve(sellableRooms: 2);
        var ex = Assert.Throws<DomainException>(() => row.Reserve(sellableRooms: 2));

        Assert.Equal(ErrorCodes.NoAvailability, ex.Code);
        Assert.Equal(2, row.Booked);
    }

    [Fact]
    public void Every_change_bumps_the_concurrency_version()
    {
        var row = new RoomInventory(1, new DateOnly(2027, 3, 10));

        row.Reserve(sellableRooms: 1);
        row.Release();

        Assert.Equal(0, row.Booked);
        Assert.Equal(2, row.Version);
    }

    [Fact]
    public void Guest_email_is_normalized()
    {
        Assert.Equal("ana@example.com", new Guest("Ana", "Petrova", " Ana@Example.com ", null).Email);
    }
}
