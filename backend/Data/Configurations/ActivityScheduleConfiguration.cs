using Kineline.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kineline.Api.Data.Configurations;

public sealed class ActivityScheduleConfiguration : IEntityTypeConfiguration<ActivitySchedule>
{
    public void Configure(EntityTypeBuilder<ActivitySchedule> builder)
    {
        builder.ToTable("ActivitySchedule", table =>
        {
            table.HasCheckConstraint("CK_ActivitySchedule_Capacity_Positive", "\"Capacity\" > 0");
            table.HasCheckConstraint("CK_ActivitySchedule_Duration_Positive", "\"DurationMinutes\" > 0");
        });
        builder.HasKey(schedule => schedule.Id);
        builder.HasIndex(schedule => new { schedule.ActivityId, schedule.DayOfWeek, schedule.LocalStartTime })
            .IsUnique();
        builder.HasOne<Activity>()
            .WithMany(activity => activity.Schedules)
            .HasForeignKey(schedule => schedule.ActivityId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
