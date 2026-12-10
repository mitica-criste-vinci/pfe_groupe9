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
        builder.Property(activity => activity.Slug).IsRequired().HasMaxLength(80);
        builder.Property(activity => activity.Summary).IsRequired().HasMaxLength(200).HasDefaultValue("");
        builder.Property(activity => activity.Description).IsRequired().HasMaxLength(1000).HasDefaultValue("");
        builder.Property(activity => activity.IsActive).HasDefaultValue(true);
        builder.Property(activity => activity.PresentationJson).HasColumnType("jsonb");
        builder.Property(activity => activity.PresentationDraftJson).HasColumnType("jsonb");
        builder.HasIndex(activity => activity.Slug).IsUnique().HasDatabaseName("UX_Activity_Slug");
    }
}
