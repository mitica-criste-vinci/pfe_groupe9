using Kineline.Api.Data;
using Kineline.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kineline.Api.Data.Configurations;

public sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("Payment", table => table.HasCheckConstraint(
            "CK_Payment_ExactlyOneTarget",
            "((\"ReservationId\" IS NOT NULL AND \"ClientSubscriptionId\" IS NULL) OR " +
            "(\"ReservationId\" IS NULL AND \"ClientSubscriptionId\" IS NOT NULL))"));
        builder.HasKey(payment => payment.Id);
        builder.Property(payment => payment.Method).IsRequired();
        builder.Property(payment => payment.Status).IsRequired();
        builder.HasOne(payment => payment.Reservation)
            .WithMany(reservation => reservation.Payments)
            .HasForeignKey(payment => payment.ReservationId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(payment => payment.ClientSubscription)
            .WithMany(subscription => subscription.Payments)
            .HasForeignKey(payment => payment.ClientSubscriptionId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(payment => payment.RecordedByUser)
            .WithMany()
            .HasForeignKey(payment => payment.RecordedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
