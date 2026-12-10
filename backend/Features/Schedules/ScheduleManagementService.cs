using Kineline.Api.Data;
using Kineline.Api.Data.DTOs;
using Kineline.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Services;

/// <summary>
/// Horaires hebdomadaires gérés par le gestionnaire. Les séances futures suivent l'horaire :
/// un nouveau créneau crée tout de suite ses séances, un créneau retiré ou déplacé retire ses
/// séances futures vides. Les séances qui ont déjà des inscrits restent : le gestionnaire décide
/// lui-même de les annuler (les clients sont alors prévenus et recrédités).
/// </summary>
public sealed class ScheduleManagementService(ApplicationDbContext db, ISessionsService sessions)
{
    internal const string RetiredReason = "Créneau retiré de l’horaire";
    private static readonly TimeZoneInfo Brussels = TimeZoneInfo.FindSystemTimeZoneById("Europe/Brussels");

    public async Task<IReadOnlyList<ScheduleAdminDto>> GetSchedules(int? activityId, CancellationToken ct)
    {
        var query = db.ActivitySchedules.AsQueryable();
        if (activityId is int id) query = query.Where(slot => slot.ActivityId == id);
        var slots = await query.ToListAsync(ct);
        return slots
            .OrderBy(slot => slot.ActivityId).ThenBy(slot => DayIndex(slot.DayOfWeek)).ThenBy(slot => slot.LocalStartTime)
            .Select(ToDto)
            .ToList();
    }

    public async Task<BillingResult<ScheduleChangeDto>> Create(ScheduleRequest request, CancellationToken ct)
    {
        if (!await db.Activities.AnyAsync(activity => activity.Id == request.ActivityId, ct))
            return Fail(BillingErrorCode.NotFound, "Activité introuvable.");
        var start = ParseTime(request.StartTime);
        if (await Overlaps(request.ActivityId, request.DayOfWeek, start, excludingId: null, ct))
            return Fail(BillingErrorCode.Conflict, "Ce créneau existe déjà pour cette activité.");

        var slot = NewSlot(request.ActivityId, request);
        db.ActivitySchedules.Add(slot);
        await db.SaveChangesAsync(ct);

        var created = await GenerateUpcoming(ct);
        return BillingResult<ScheduleChangeDto>.Ok(new ScheduleChangeDto(ToDto(slot), created, 0, 0,
            created > 0 ? $"Créneau ajouté : {created} séance(s) planifiée(s) dans les prochaines semaines." : "Créneau ajouté."));
    }

    public async Task<BillingResult<ScheduleChangeDto>> Update(int id, ScheduleRequest request, CancellationToken ct)
    {
        var slot = await db.ActivitySchedules.SingleOrDefaultAsync(item => item.Id == id, ct);
        if (slot is null) return Fail(BillingErrorCode.NotFound, "Créneau introuvable.");
        var start = ParseTime(request.StartTime);
        if (await Overlaps(slot.ActivityId, request.DayOfWeek, start, excludingId: id, ct))
            return Fail(BillingErrorCode.Conflict, "Ce créneau existe déjà pour cette activité.");

        var moved = slot.DayOfWeek != request.DayOfWeek || slot.LocalStartTime != start;
        var upcoming = await UpcomingSessionsOf(slot, ct);
        int removed = 0, kept = 0;

        if (moved)
        {
            // Le créneau change de jour ou d'heure : ses anciennes séances vides disparaissent,
            // les nouvelles sont générées au nouvel horaire.
            (removed, kept) = Retire(upcoming);
        }
        else
        {
            // Même jour et même heure : les séances à venir reprennent la durée, le coach et la
            // capacité (sans descendre sous le nombre de places déjà réservées).
            foreach (var item in upcoming)
            {
                item.Session.DurationMinutes = request.DurationMinutes;
                item.Session.CoachName = Clean(request.CoachName);
                item.Session.Capacity = Math.Max(request.Capacity, item.ReservedPlaces);
            }
        }

        slot.DayOfWeek = request.DayOfWeek;
        slot.LocalStartTime = start;
        slot.DurationMinutes = request.DurationMinutes;
        slot.Capacity = request.Capacity;
        slot.CoachName = Clean(request.CoachName);
        await db.SaveChangesAsync(ct);

        var created = moved ? await GenerateUpcoming(ct) : 0;
        return BillingResult<ScheduleChangeDto>.Ok(new ScheduleChangeDto(ToDto(slot), created, removed, kept,
            Summary("Créneau modifié.", created, removed, kept)));
    }

    public async Task<BillingResult<ScheduleChangeDto>> Delete(int id, CancellationToken ct)
    {
        var slot = await db.ActivitySchedules.SingleOrDefaultAsync(item => item.Id == id, ct);
        if (slot is null) return Fail(BillingErrorCode.NotFound, "Créneau introuvable.");

        var activityActive = await db.Activities.AnyAsync(activity => activity.Id == slot.ActivityId && activity.IsActive, ct);
        var others = await db.ActivitySchedules.CountAsync(item => item.ActivityId == slot.ActivityId && item.Id != id, ct);
        if (activityActive && others == 0)
            return Fail(BillingErrorCode.Conflict,
                "C’est le dernier créneau de cette activité : une activité proposée aux clients doit garder au moins une séance par semaine. " +
                "Ajoutez d’abord un autre créneau, ou retirez l’activité de l’offre.");

        var (removed, kept) = Retire(await UpcomingSessionsOf(slot, ct));
        db.ActivitySchedules.Remove(slot);
        await db.SaveChangesAsync(ct);
        return BillingResult<ScheduleChangeDto>.Ok(new ScheduleChangeDto(null, 0, removed, kept,
            Summary("Créneau supprimé.", 0, removed, kept)));
    }

    /// <summary>Génère les séances des créneaux actifs jusqu'à l'horizon habituel (3 mois).</summary>
    internal async Task<int> GenerateUpcoming(CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, Brussels).DateTime);
        return Math.Max(0, await sessions.GenerateSessions(today, SessionGenerationPolicy.EndExclusive(today), ct));
    }

    /// <summary>
    /// Lancement repoussé : les séances à venir d’avant la nouvelle date sont retirées (supprimées,
    /// ou annulées si quelqu’un y a déjà été inscrit) ; celles qui ont des inscrits restent.
    /// </summary>
    internal async Task<(int Removed, int Kept)> RetireBefore(int activityId, DateOnly launch, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var launchUtc = ActivityLaunch.StartUtc(launch);
        var upcoming = await db.Sessions
            .Where(session => session.ActivityId == activityId
                && session.StartsAtUtc > now
                && session.StartsAtUtc < launchUtc
                && session.Status != SessionStatus.Cancelled)
            .Select(session => new
            {
                Session = session,
                Reserved = session.Reservations.Where(r => r.CancelledAtUtc == null).Sum(r => (int?)r.PartySize) ?? 0,
                HasHistory = session.Reservations.Any() || session.WaitlistEntries.Any()
            })
            .ToListAsync(ct);
        var result = Retire(upcoming.Select(item => new UpcomingSession(item.Session, item.Reserved, item.HasHistory)));
        await db.SaveChangesAsync(ct);
        return result;
    }

    internal static ActivitySchedule NewSlot(int activityId, ScheduleRequest request) => new()
    {
        ActivityId = activityId,
        DayOfWeek = request.DayOfWeek,
        LocalStartTime = ParseTime(request.StartTime),
        DurationMinutes = request.DurationMinutes,
        Capacity = request.Capacity,
        CoachName = Clean(request.CoachName)
    };

    internal static ScheduleAdminDto ToDto(ActivitySchedule slot) => new(
        slot.Id, slot.ActivityId, slot.DayOfWeek, slot.LocalStartTime.ToString("HH:mm"),
        slot.DurationMinutes, slot.Capacity, slot.CoachName);

    private sealed record UpcomingSession(Session Session, int ReservedPlaces, bool HasHistory);

    /// <summary>Séances à venir (non annulées) générées pour ce créneau : même activité, même jour, même heure.</summary>
    private async Task<List<UpcomingSession>> UpcomingSessionsOf(ActivitySchedule slot, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var candidates = await db.Sessions
            .Where(session => session.ActivityId == slot.ActivityId
                && session.StartsAtUtc > now
                && session.Status != SessionStatus.Cancelled)
            .Select(session => new
            {
                Session = session,
                Reserved = session.Reservations.Where(r => r.CancelledAtUtc == null).Sum(r => (int?)r.PartySize) ?? 0,
                HasHistory = session.Reservations.Any() || session.WaitlistEntries.Any()
            })
            .ToListAsync(ct);

        return candidates
            .Where(item =>
            {
                var local = TimeZoneInfo.ConvertTime(item.Session.StartsAtUtc, Brussels);
                return local.DayOfWeek == slot.DayOfWeek && TimeOnly.FromDateTime(local.DateTime) == slot.LocalStartTime;
            })
            .Select(item => new UpcomingSession(item.Session, item.Reserved, item.HasHistory))
            .ToList();
    }

    /// <summary>
    /// Retire les séances sans inscrit : supprimées si personne n'y a jamais été inscrit, sinon
    /// marquées annulées pour garder l'historique. Les séances avec des inscrits sont conservées.
    /// </summary>
    private (int Removed, int Kept) Retire(IEnumerable<UpcomingSession> upcoming)
    {
        int removed = 0, kept = 0;
        foreach (var item in upcoming)
        {
            if (item.ReservedPlaces > 0) { kept++; continue; }
            if (item.HasHistory)
            {
                item.Session.Status = SessionStatus.Cancelled;
                item.Session.CancellationReason = RetiredReason;
            }
            else db.Sessions.Remove(item.Session);
            removed++;
        }
        return (removed, kept);
    }

    private Task<bool> Overlaps(int activityId, DayOfWeek day, TimeOnly start, int? excludingId, CancellationToken ct) =>
        db.ActivitySchedules.AnyAsync(slot => slot.ActivityId == activityId && slot.DayOfWeek == day
            && slot.LocalStartTime == start && slot.Id != excludingId, ct);

    private static string Summary(string head, int created, int removed, int kept)
    {
        var parts = new List<string> { head };
        if (created > 0) parts.Add($"{created} séance(s) planifiée(s).");
        if (removed > 0) parts.Add($"{removed} séance(s) vide(s) retirée(s) du calendrier.");
        if (kept > 0) parts.Add($"{kept} séance(s) avec des inscrits conservée(s) : annulez-les depuis « Séances » si nécessaire.");
        return string.Join(" ", parts);
    }

    internal static TimeOnly ParseTime(string value) => TimeOnly.ParseExact(value, "HH:mm");
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static int DayIndex(DayOfWeek day) => ((int)day + 6) % 7; // lundi d'abord

    private static BillingResult<ScheduleChangeDto> Fail(BillingErrorCode code, string message) =>
        BillingResult<ScheduleChangeDto>.Fail(code, message);
}
