using Kineline.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kineline.Api.Data.Configurations;

public sealed class ClientSubscriptionConfiguration : IEntityTypeConfiguration<ClientSubscription>
{
    public void Configure(EntityTypeBuilder<ClientSubscription> builder)
    {
        builder.ToTable("ClientSubscription");
        builder.HasKey(subscription => subscription.Id);
        builder.Property(subscription => subscription.UserId).IsRequired();
        builder.Property(subscription => subscription.Status).IsRequired();
        builder.HasOne(subscription => subscription.User)
            .WithMany()
            .HasForeignKey(subscription => subscription.UserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(subscription => subscription.SubscriptionPlan)
            .WithMany(plan => plan.ClientSubscriptions)
            .HasForeignKey(subscription => subscription.SubscriptionPlanId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
