using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Data;

public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<ApplicationActivity> Activities => Set<ApplicationActivity>();
    public DbSet<ApplicationSession> Sessions => Set<ApplicationSession>();

    public DbSet<ApplicationSessionBooking> SessionBookings
        => Set<ApplicationSessionBooking>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<ApplicationActivity>().HasIndex(activity => activity.Code).IsUnique();

        var booking = modelBuilder.Entity<ApplicationSessionBooking>();

        booking.HasKey(b => new { b.SessionId, b.UserId });

        booking.HasOne<ApplicationSession>()
            .WithMany()
            .HasForeignKey(b => b.SessionId);

        booking.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(b => b.UserId);
    }
}