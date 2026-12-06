using Kineline.Api.Data;
using Kineline.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kineline.Api.Data.Configurations;

public sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        // Un paiement vise au plus une cible. Un paiement réglé doit avoir sa cible :
        // pour un achat de formule, l'abonnement est créé au moment où le paiement passe à « Paid ».
        builder.ToTable("Payment", table =>
        {
            table.HasCheckConstraint(
                "CK_Payment_AtMostOneTarget",
                "NOT (\"ReservationId\" IS NOT NULL AND \"ClientSubscriptionId\" IS NOT NULL)");
            table.HasCheckConstraint(
                "CK_Payment_PaidHasTarget",
                "\"Status\" <> 'Paid' OR \"ReservationId\" IS NOT NULL OR \"ClientSubscriptionId\" IS NOT NULL");
            table.HasCheckConstraint("CK_Payment_PositiveAmount", "\"AmountCents\" > 0");
        });
        builder.HasKey(payment => payment.Id);
        builder.Property(payment => payment.Method).IsRequired().HasMaxLength(32);
        builder.Property(payment => payment.Status).IsRequired().HasMaxLength(32);
        builder.Property(payment => payment.ProviderSessionId).HasMaxLength(128);
        builder.Property(payment => payment.FailureReason).HasMaxLength(300);
        builder.HasIndex(payment => payment.ProviderSessionId)
            .IsUnique()
            .HasDatabaseName("UX_Payment_ProviderSessionId");
        builder.HasIndex(payment => payment.ClientSubscriptionId)
            .IsUnique()
            .HasDatabaseName("UX_Payment_ClientSubscriptionId");
        builder.HasIndex(payment => new { payment.UserId, payment.Status });
        builder.HasIndex(payment => payment.PaidAtUtc);
        builder.HasOne(payment => payment.Reservation)
            .WithMany(reservation => reservation.Payments)
            .HasForeignKey(payment => payment.ReservationId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(payment => payment.ClientSubscription)
            .WithMany(subscription => subscription.Payments)
            .HasForeignKey(payment => payment.ClientSubscriptionId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(payment => payment.SubscriptionPlan)
            .WithMany()
            .HasForeignKey(payment => payment.SubscriptionPlanId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(payment => payment.User)
            .WithMany()
            .HasForeignKey(payment => payment.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(payment => payment.RecordedByUser)
            .WithMany()
            .HasForeignKey(payment => payment.RecordedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
