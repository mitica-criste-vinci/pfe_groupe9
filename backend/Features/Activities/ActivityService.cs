using Kineline.Api.Data;
using Kineline.Api.Data.DTOs;
using Kineline.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Services;

public class ActivityService(ApplicationDbContext db) : IActivityService
{
    public async Task<IReadOnlyList<ActivityDto>> GetActivities(CancellationToken ct)
    {
        return await db.Activities
            .OrderBy(activity => activity.Name)
            .Select(activity => new ActivityDto(activity.Id, activity.Name, activity.Slug, activity.Summary, activity.Description, activity.IsActive, activity.StartsOn))
            .ToListAsync(ct);
    }

    public async Task<ActivityFullDto?> GetFullActivityById(int id, CancellationToken ct)
    {
        return await db.Activities
            .Where(activity => activity.Id == id)
            .Select(activity => new ActivityFullDto(
                activity.Id,
                activity.Name,
                activity.Slug,
                activity.Summary,
                activity.Description,
                activity.IsActive,
                activity.Schedules
                    .OrderBy(schedule => schedule.DayOfWeek)
                    .ThenBy(schedule => schedule.LocalStartTime)
                    .Select(schedule => new ActivityScheduleDto(
                        schedule.Id,
                        schedule.ActivityId,
                        schedule.DayOfWeek,
                        schedule.LocalStartTime,
                        schedule.DurationMinutes,
                        schedule.Capacity,
                        schedule.CoachName))
                    .ToList(),
                activity.StartsOn))
            .SingleOrDefaultAsync(ct);
    }

    public async Task<IReadOnlyList<ActivityScheduleDto>> GetActivitySchedules(int? activityId,
        CancellationToken ct)
    {
        IQueryable<ActivitySchedule> query = db.ActivitySchedules;
        if (activityId != null)
            query = query.Where(schedule => schedule.ActivityId == activityId);

        return await query
            .OrderBy(schedule => schedule.DayOfWeek)
            .ThenBy(schedule => schedule.LocalStartTime)
            .Select(schedule => new ActivityScheduleDto(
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