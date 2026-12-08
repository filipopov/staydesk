using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using StayDesk.Application.Abstractions;
using StayDesk.Domain.Guests;
using StayDesk.Domain.Inventory;
using StayDesk.Domain.Reservations;
using StayDesk.Domain.Rooms;

namespace StayDesk.Infrastructure.Persistence;

public sealed class StayDeskDbContext(DbContextOptions<StayDeskDbContext> options) : DbContext(options), IStayDeskDb
{
    public DbSet<RoomType> RoomTypes => Set<RoomType>();

    public DbSet<Room> Rooms => Set<Room>();

    public DbSet<Guest> Guests => Set<Guest>();

    public DbSet<Reservation> Reservations => Set<Reservation>();

    public DbSet<RoomInventory> Inventory => Set<RoomInventory>();

    public void ClearTracking() => ChangeTracker.Clear();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(StayDeskDbContext).Assembly);

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // MySql.EntityFrameworkCore 10 reads DATE columns as DateTime and fails to cast them to DateOnly
        // when materializing entities. Converting explicitly keeps DateOnly in the domain and DATE in MySQL.
        configurationBuilder.Properties<DateOnly>()
            .HaveConversion<DateOnlyToDateTimeConverter>()
            .HaveColumnType("date");
    }

    private sealed class DateOnlyToDateTimeConverter() : ValueConverter<DateOnly, DateTime>(
        date => date.ToDateTime(TimeOnly.MinValue),
        dateTime => DateOnly.FromDateTime(dateTime));
}
