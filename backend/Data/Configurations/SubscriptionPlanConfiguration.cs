using Kineline.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kineline.Api.Data.Configurations;

public sealed class SubscriptionPlanConfiguration : IEntityTypeConfiguration<SubscriptionPlan>
{
    public void Configure(EntityTypeBuilder<SubscriptionPlan> builder)
    {
        builder.ToTable("SubscriptionPlan");
        builder.HasKey(plan => plan.Id);
        builder.Property(plan => plan.Name).IsRequired();
        builder.Property(plan => plan.IsActive).HasDefaultValue(true);
        builder.HasOne(plan => plan.Activity)
            .WithMany(activity => activity.SubscriptionPlans)
            .HasForeignKey(plan => plan.ActivityId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(plan => plan.SecondaryActivity)
            .WithMany()
            .HasForeignKey(plan => plan.SecondaryActivityId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
