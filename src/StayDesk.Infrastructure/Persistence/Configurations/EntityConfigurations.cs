using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StayDesk.Domain.Guests;
using StayDesk.Domain.Inventory;
using StayDesk.Domain.Reservations;
using StayDesk.Domain.Rooms;

namespace StayDesk.Infrastructure.Persistence.Configurations;

// Fluent mappings keep the domain free of persistence attributes (the JPA equivalent would be orm.xml).

internal sealed class RoomTypeConfiguration : IEntityTypeConfiguration<RoomType>
{
    public void Configure(EntityTypeBuilder<RoomType> b)
    {
        b.ToTable("room_types");
        b.Property(t => t.Code).HasMaxLength(10).IsRequired();
        b.HasIndex(t => t.Code).IsUnique();
        b.Property(t => t.Name).HasMaxLength(100).IsRequired();
        b.Property(t => t.BaseRate).HasPrecision(10, 2);
        b.HasMany(t => t.Rooms).WithOne(r => r.RoomType).HasForeignKey(r => r.RoomTypeId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class RoomConfiguration : IEntityTypeConfiguration<Room>
{
    public void Configure(EntityTypeBuilder<Room> b)
    {
        b.ToTable("rooms");
        b.Property(r => r.Number).HasMaxLength(10).IsRequired();
        b.HasIndex(r => r.Number).IsUnique();
        b.Property(r => r.Housekeeping).HasConversion<string>().HasMaxLength(20);
        b.Ignore(r => r.IsSellable);
    }
}

internal sealed class GuestConfiguration : IEntityTypeConfiguration<Guest>
{
    public void Configure(EntityTypeBuilder<Guest> b)
    {
        b.ToTable("guests");
        b.Property(g => g.FirstName).HasMaxLength(100).IsRequired();
        b.Property(g => g.LastName).HasMaxLength(100).IsRequired();
        b.Property(g => g.Email).HasMaxLength(200).IsRequired();
        b.HasIndex(g => g.Email).IsUnique();
        b.Property(g => g.Phone).HasMaxLength(40);
        b.Ignore(g => g.FullName);
    }
}

internal sealed class ReservationConfiguration : IEntityTypeConfiguration<Reservation>
{
    public void Configure(EntityTypeBuilder<Reservation> b)
    {
        b.ToTable("reservations");
        b.Property(r => r.ConfirmationCode).HasMaxLength(12).IsRequired();
        b.HasIndex(r => r.ConfirmationCode).IsUnique();
        b.Property(r => r.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(r => r.TotalAmount).HasPrecision(10, 2);
        b.Ignore(r => r.Stay);
        b.HasOne(r => r.Guest).WithMany().HasForeignKey(r => r.GuestId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(r => r.RoomType).WithMany().HasForeignKey(r => r.RoomTypeId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(r => r.Room).WithMany().HasForeignKey(r => r.RoomId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(r => new { r.Status, r.Arrival });
        b.HasIndex(r => new { r.Status, r.Departure });
    }
}

internal sealed class RoomInventoryConfiguration : IEntityTypeConfiguration<RoomInventory>
{
    public void Configure(EntityTypeBuilder<RoomInventory> b)
    {
        b.ToTable("room_inventory");
        b.HasKey(i => new { i.RoomTypeId, i.Date });
        b.Property(i => i.Version).IsConcurrencyToken();
        b.HasOne<RoomType>().WithMany().HasForeignKey(i => i.RoomTypeId).OnDelete(DeleteBehavior.Restrict);
    }
}
