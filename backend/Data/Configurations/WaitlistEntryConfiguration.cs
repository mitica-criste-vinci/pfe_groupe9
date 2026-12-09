using Kineline.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kineline.Api.Data.Configurations;

public sealed class WaitlistEntryConfiguration : IEntityTypeConfiguration<WaitlistEntry>
{
    public void Configure(EntityTypeBuilder<WaitlistEntry> builder)
    {
        builder.ToTable("WaitlistEntry");
        builder.HasKey(entry => entry.Id);
        builder.Property(entry => entry.UserId).IsRequired();
        builder.Property(entry => entry.Status).HasConversion<string>().IsRequired();
        builder.HasIndex(entry => new { entry.SessionId, entry.UserId })
            .IsUnique()
            .HasDatabaseName("UX_WaitlistEntry_SessionId_UserId");
        builder.HasOne(entry => entry.Session)
            .WithMany(session => session.WaitlistEntries)
            .HasForeignKey(entry => entry.SessionId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(entry => entry.User)
            .WithMany()
            .HasForeignKey(entry => entry.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
