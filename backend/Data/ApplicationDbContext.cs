using Kineline.Api.Data.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Data;

public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
<<<<<<< HEAD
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
=======
    public DbSet<Activity> Activities => Set<Activity>();
    public DbSet<ActivitySchedule> ActivitySchedules => Set<ActivitySchedule>();
    public DbSet<Session> Sessions => Set<Session>();
    public DbSet<ClosurePeriod> ClosurePeriods => Set<ClosurePeriod>();
    public DbSet<SubscriptionPlan> SubscriptionPlans => Set<SubscriptionPlan>();
    public DbSet<ClientSubscription> ClientSubscriptions => Set<ClientSubscription>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<WaitlistEntry> WaitlistEntries => Set<WaitlistEntry>();
    public DbSet<Notification> Notifications => Set<Notification>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
>>>>>>> origin/dev
    }
}