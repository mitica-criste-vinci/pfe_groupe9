using System.Globalization;

namespace Kineline.Api.Services;

public static class CancellationPolicy
{
    private static readonly TimeZoneInfo Brussels = TimeZoneInfo.FindSystemTimeZoneById("Europe/Brussels");

    // Séance du matin (avant 13h) : annulation au plus tard la veille à 18h.
    // Séance de l'après-midi (13h–18h, normalement inexistante) : au plus tard 4 heures avant.
    // Séance du soir (à partir de 18h) : au plus tard le jour même à 13h.
    // Après la date limite, le client peut encore libérer sa place mais la séance reste décomptée.
    private static readonly TimeOnly AfternoonStartsAt = new(13, 0);
    private static readonly TimeOnly EveningStartsAt = new(18, 0);
    private static readonly TimeOnly MorningSessionDeadline = new(18, 0);
    private static readonly TimeOnly EveningSessionDeadline = new(13, 0);
    private static readonly TimeSpan AfternoonNotice = TimeSpan.FromHours(4);

    public static DateTimeOffset DeadlineFor(DateTimeOffset sessionStartsAtUtc)
    {
        var local = TimeZoneInfo.ConvertTime(sessionStartsAtUtc, Brussels);
        var date = DateOnly.FromDateTime(local.DateTime);
        var time = TimeOnly.FromDateTime(local.DateTime);

        if (time >= AfternoonStartsAt && time < EveningStartsAt)
            return sessionStartsAtUtc - AfternoonNotice;

        var isMorningSession = time < AfternoonStartsAt;
        var deadlineDate = isMorningSession ? date.AddDays(-1) : date;
        var deadlineTime = isMorningSession ? MorningSessionDeadline : EveningSessionDeadline;
        var localDeadline = deadlineDate.ToDateTime(deadlineTime, DateTimeKind.Unspecified);
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(localDeadline, Brussels));
    }

    public static string FormatLocal(DateTimeOffset utc) =>
        TimeZoneInfo.ConvertTime(utc, Brussels).ToString("dd/MM/yyyy 'à' HH:mm", CultureInfo.InvariantCulture);
}