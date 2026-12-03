using Kineline.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Sessions;

public static class SessionsEndpoints
{
    public static void MapSessionEndpoints(this WebApplication app)
    {
        var activities = app.MapGroup("/api/activities");

        activities.MapGet("/", async (ApplicationDbContext db, CancellationToken ct) =>
            await db.Activities
                .Where(activity => activity.Code != null)
                .OrderBy(activity => activity.Name)
                .Select(activity => new ActivityResponse(
                    activity.Code!, activity.Name, activity.Capacity, activity.DurationInMinutes))
                .ToListAsync(ct));

        activities.MapPatch("/{code}", async (
            string code, UpdateActivityRequest request, ApplicationDbContext db, CancellationToken ct) =>
        {
            if ((request.Capacity is null && request.DurationInMinutes is null)
                || request.Capacity is <= 0 || request.DurationInMinutes is <= 0)
                return Results.BadRequest("Indiquez une capacité ou une durée strictement positive.");

            var activity = await db.Activities.SingleOrDefaultAsync(item => item.Code == code, ct);
            if (activity is null)
                return Results.NotFound();

            if (request.Capacity is int capacity)
                activity.Capacity = capacity;
            if (request.DurationInMinutes is int duration)
                activity.DurationInMinutes = duration;

            await db.SaveChangesAsync(ct);
            return Results.Ok(new ActivityResponse(code, activity.Name, activity.Capacity, activity.DurationInMinutes));
        }).RequireAuthorization(policy => policy.RequireRole("Gestionnaire"));

        var sessions = app.MapGroup("/api/sessions");

        sessions.MapGet("/",
            async ([AsParameters] SessionFilters filters, ApplicationDbContext db, CancellationToken ct) =>
            {
                if (string.IsNullOrWhiteSpace(filters.Activity))
                    return Results.BadRequest("Sélectionnez une activité.");

                var code = filters.Activity.Trim().ToLowerInvariant();
                if (!await db.Activities.AnyAsync(activity => activity.Code == code, ct))
                    return Results.BadRequest("L’activité indiquée n’existe pas.");

                var today = SessionSchedule.Today;
                var firstDay = filters.Date ?? today;
                if (firstDay >= today.AddDays(SessionSchedule.DaysAhead))
                    return Results.Ok(Array.Empty<object>());

                var starts = SessionSchedule.StartsFor(code, firstDay, filters.Date.HasValue ? 1 : 7).ToArray();
                var result = await db.Sessions
                    .Where(session => session.Activity.Code == code && starts.Contains(session.StartsAtUtc))
                    .OrderBy(session => session.StartsAtUtc)
                    .ThenBy(session => session.Id)
                    .Select(session => new
                    {
                        session.Id,
                        session.StartsAtUtc,
                        Activity = session.Activity.Name,
                        session.Activity.Capacity,
                        session.Activity.DurationInMinutes,
                        Reserved = db.SessionBookings.Count(booking => booking.SessionId == session.Id)
                    })
                    .ToListAsync(ct);

                return Results.Ok(result);
            });
    }
}