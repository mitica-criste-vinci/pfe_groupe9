using Kineline.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kineline.Api.Data.Configurations;

public sealed class ActivityConfiguration : IEntityTypeConfiguration<Activity>
{
    public void Configure(EntityTypeBuilder<Activity> builder)
    {
        builder.ToTable("Activity");
        builder.HasKey(activity => activity.Id);
        builder.Property(activity => activity.Name).IsRequired();
        builder.Property(activity => activity.IsActive).HasDefaultValue(true);
    }
}
