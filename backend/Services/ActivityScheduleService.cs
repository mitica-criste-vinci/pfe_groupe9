using Kineline.Api.Data;
using Kineline.Api.Data.DTOs;
using Kineline.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Services;

public class ActivityScheduleService(ApplicationDbContext db) : IActivityScheduleService
{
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