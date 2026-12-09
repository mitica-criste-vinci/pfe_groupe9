using Kineline.Api.Data;
using Kineline.Api.Data.DTOs;
using Kineline.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Services;

public class ActivityService(ApplicationDbContext db) : IActivityService
{
    public async Task<IReadOnlyList<ActivityDto>> GetActivities(CancellationToken ct)
    {
        var activities = await db.Activities
            .OrderBy(activity => activity.Name)
            .Select(activity => new { Dto = new ActivityDto(activity.Id, activity.Name, activity.Slug, activity.Summary, activity.Description, activity.IsActive, activity.StartsOn, null), activity.PresentationJson })
            .ToListAsync(ct);
        return activities
            .Select(item => item.Dto with { Presentation = ActivityPresentation.Parse(item.PresentationJson) })
            .ToList();
    }

    public async Task<ActivityFullDto?> GetFullActivityById(int id, CancellationToken ct)
    {
        var found = await db.Activities
            .Where(activity => activity.Id == id)
            .Select(activity => new { activity.PresentationJson, Dto = new ActivityFullDto(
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
                activity.StartsOn,
                null) })
            .SingleOrDefaultAsync(ct);
        return found?.Dto with { Presentation = ActivityPresentation.Parse(found.PresentationJson) };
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