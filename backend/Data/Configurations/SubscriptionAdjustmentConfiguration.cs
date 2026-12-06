using Kineline.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kineline.Api.Data.Configurations;

public sealed class SubscriptionAdjustmentConfiguration : IEntityTypeConfiguration<SubscriptionAdjustment>
{
    public void Configure(EntityTypeBuilder<SubscriptionAdjustment> builder)
    {
        builder.ToTable("SubscriptionAdjustment");
        builder.HasKey(adjustment => adjustment.Id);
        builder.Property(adjustment => adjustment.Kind).IsRequired().HasMaxLength(20);
        builder.Property(adjustment => adjustment.Reason).IsRequired().HasMaxLength(40);
        builder.Property(adjustment => adjustment.Comment).HasMaxLength(500);
        builder.HasIndex(adjustment => adjustment.CreatedAtUtc);
        builder.HasOne(adjustment => adjustment.ClientSubscription)
            .WithMany(subscription => subscription.Adjustments)
            .HasForeignKey(adjustment => adjustment.ClientSubscriptionId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(adjustment => adjustment.PerformedByUser)
            .WithMany()
            .HasForeignKey(adjustment => adjustment.PerformedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
