using Kineline.Api.Data;
using Kineline.Api.Data.DTOs;
using Kineline.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Services;

public class ActivityService(ApplicationDbContext db) : IActivityService
{
    public async Task<IReadOnlyList<ActivityResponse>> GetActivities(CancellationToken ct)
    {
        return await db.Activities
            .OrderBy(activity => activity.Name)
            .Select(activity => new ActivityResponse(activity.Id, activity.Name, activity.IsActive))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ActivityScheduleResponse>> GetActivitySchedules(int? activityId,
        CancellationToken ct)
    {
        IQueryable<ActivitySchedule> query = db.ActivitySchedules;
        if (activityId != null)
            query = query.Where(schedule => schedule.ActivityId == activityId);

        return await query
            .OrderBy(schedule => schedule.DayOfWeek)
            .ThenBy(schedule => schedule.LocalStartTime)
            .Select(schedule => new ActivityScheduleResponse(
                schedule.Id,
                schedule.ActivityId,
                schedule.DayOfWeek,
                schedule.LocalStartTime,
                schedule.DurationMinutes,
                schedule.Capacity,
                schedule.CoachName
            )).ToListAsync(ct);
    }
}