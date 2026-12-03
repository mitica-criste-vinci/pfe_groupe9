using Kineline.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Sessions;

internal static class SessionSchedule
{
    internal const int DaysAhead = 84;
    private static readonly TimeZoneInfo PoolZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Brussels");

    private static readonly (string Activity, DayOfWeek Day, TimeOnly[] Starts)[] Slots =
    [
        ("aquabike", DayOfWeek.Monday, [new(18, 30), new(19, 30), new(20, 15)]),
        ("aquabike", DayOfWeek.Wednesday, [new(17, 45), new(18, 30), new(19, 30), new(20, 15)]),
        ("aquabike", DayOfWeek.Friday, [new(12, 30)]),
        ("aquabike", DayOfWeek.Saturday, [new(9, 0), new(9, 45), new(10, 30)]),
        ("aquagym", DayOfWeek.Monday, [new(13, 0), new(13, 45)]),
        ("aquagym", DayOfWeek.Tuesday, [new(9, 45), new(10, 30)]),
        ("aquagym", DayOfWeek.Thursday, [new(10, 0), new(10, 45)]),
        ("aquapower", DayOfWeek.Tuesday, [new(18, 30), new(19, 15)]),
        ("aquapower", DayOfWeek.Thursday, [new(18, 30), new(19, 15)])
    ];

    internal static DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, PoolZone));

    internal static IEnumerable<DateTime> StartsFor(string activity, DateOnly firstDay, int days)
    {
        for (var offset = 0; offset < days; offset++)
        {
            var day = firstDay.AddDays(offset);
            foreach (var slot in Slots.Where(slot => slot.Activity == activity && slot.Day == day.DayOfWeek))
            {
                foreach (var start in slot.Starts)
                    yield return TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(start), PoolZone);
            }
        }
    }

    internal static async Task PopulateAsync(ApplicationDbContext db, CancellationToken ct)
    {
        // Serialize schedule generation across app instances while reusing any existing occurrences.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(1936028003)", ct);

        var today = Today;
        var firstUtc = TimeZoneInfo.ConvertTimeToUtc(today.ToDateTime(TimeOnly.MinValue), PoolZone);
        var endUtc = TimeZoneInfo.ConvertTimeToUtc(today.AddDays(DaysAhead).ToDateTime(TimeOnly.MinValue), PoolZone);
        var activities = await db.Activities.Where(activity => activity.Code != null).ToListAsync(ct);
        var existing = await db.Sessions
            .Where(session => session.StartsAtUtc >= firstUtc && session.StartsAtUtc < endUtc)
            .Select(session => new { session.ActivityId, session.StartsAtUtc })
            .ToListAsync(ct);
        var existingSlots = existing.Select(session => (session.ActivityId, session.StartsAtUtc)).ToHashSet();

        foreach (var activity in activities)
        {
            foreach (var start in StartsFor(activity.Code!, today, DaysAhead))
            {
                if (existingSlots.Add((activity.Id, start)))
                    db.Sessions.Add(new ApplicationSession { ActivityId = activity.Id, StartsAtUtc = start });
            }
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }
}

internal sealed class SessionScheduleWorker(
    IServiceScopeFactory scopeFactory, ILogger<SessionScheduleWorker> logger) : BackgroundService
{
    private DateOnly populatedDay;

    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        await PopulateAsync(cancellationToken);
        await base.StartAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            if (populatedDay != SessionSchedule.Today)
            {
                try
                {
                    await PopulateAsync(stoppingToken);
                }
                catch (Exception error) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogError(error, "Unable to populate the session timetable.");
                }
            }

        }
    }

    private async Task PopulateAsync(CancellationToken ct)
    {
        var today = SessionSchedule.Today;
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await SessionSchedule.PopulateAsync(db, ct);
        populatedDay = today;
    }
}
