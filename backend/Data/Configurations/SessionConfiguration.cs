using Kineline.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kineline.Api.Data.Configurations;

public sealed class SessionConfiguration : IEntityTypeConfiguration<Session>
{
    public void Configure(EntityTypeBuilder<Session> builder)
    {
        builder.ToTable("Session", table => table.HasCheckConstraint("CK_Session_Capacity_Positive", "\"Capacity\" > 0"));
        builder.HasKey(session => session.Id);
        builder.Property(session => session.CoachName).IsRequired();
        builder.Property(session => session.Status).IsRequired();
        builder.HasOne(session => session.Activity)
            .WithMany(activity => activity.Sessions)
            .HasForeignKey(session => session.ActivityId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
