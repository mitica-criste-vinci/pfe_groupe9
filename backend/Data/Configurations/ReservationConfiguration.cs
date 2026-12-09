using Kineline.Api.Data;
using Kineline.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kineline.Api.Data.Configurations;

public sealed class ReservationConfiguration : IEntityTypeConfiguration<Reservation>
{
    public void Configure(EntityTypeBuilder<Reservation> builder)
    {
        builder.ToTable("Reservation", table => table.HasCheckConstraint(
            "CK_Reservation_PartySize_Positive", "\"PartySize\" > 0"));
        builder.HasKey(reservation => reservation.Id);
        builder.Property(reservation => reservation.PartySize).HasDefaultValue(1);
        builder.Property(reservation => reservation.InvitedCount);
        builder.Property(reservation => reservation.GuestFirstName).HasMaxLength(100);
        builder.Property(reservation => reservation.GuestLastName).HasMaxLength(100);
        builder.Property(reservation => reservation.GuestEmail).HasMaxLength(254);
        builder.Property(reservation => reservation.Status).IsRequired();
        builder.HasIndex(reservation => new { reservation.SessionId, reservation.UserId })
            .IsUnique()
            .HasFilter("\"UserId\" IS NOT NULL")
            .HasDatabaseName("UX_Reservation_SessionId_UserId");
        builder.HasOne(reservation => reservation.Session)
            .WithMany(session => session.Reservations)
            .HasForeignKey(reservation => reservation.SessionId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(reservation => reservation.User)
            .WithMany()
            .HasForeignKey(reservation => reservation.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(reservation => reservation.CancelledByUser)
            .WithMany()
            .HasForeignKey(reservation => reservation.CancelledByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(reservation => reservation.AttendanceMarkedByUser)
            .WithMany()
            .HasForeignKey(reservation => reservation.AttendanceMarkedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(reservation => reservation.ClientSubscription)
            .WithMany(subscription => subscription.Reservations)
            .HasForeignKey(reservation => reservation.ClientSubscriptionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
