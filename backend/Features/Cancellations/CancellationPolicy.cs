using System.Globalization;

namespace Kineline.Api.Services;

public static class CancellationPolicy
{
    private static readonly TimeZoneInfo Brussels = TimeZoneInfo.FindSystemTimeZoneById("Europe/Brussels");

    // Cours du matin : tout cours qui commence avant 14h (le dernier commence à 13h45).
    // Tous les cours suivants sont des cours du soir.
    // - cours du matin : le client annule au plus tard la veille à 18h ;
    // - cours du soir : le client annule au plus tard le jour même à 12h.
    // Après la date limite, le client peut encore libérer sa place mais la séance reste décomptée.
    private static readonly TimeOnly EveningStartsAt = new(14, 0);
    private static readonly TimeOnly MorningSessionDeadline = new(18, 0);
    private static readonly TimeOnly EveningSessionDeadline = new(12, 0);

    public static bool IsMorningSession(DateTimeOffset sessionStartsAtUtc) =>
        TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(sessionStartsAtUtc, Brussels).DateTime) < EveningStartsAt;

    public static DateTimeOffset DeadlineFor(DateTimeOffset sessionStartsAtUtc)
    {
        var date = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(sessionStartsAtUtc, Brussels).DateTime);
        return IsMorningSession(sessionStartsAtUtc)
            ? AtLocal(date.AddDays(-1), MorningSessionDeadline)
            : AtLocal(date, EveningSessionDeadline);
    }

    internal static DateTimeOffset AtLocal(DateOnly date, TimeOnly time) =>
        new(TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(time, DateTimeKind.Unspecified), Brussels));

    internal static DateOnly LocalDate(DateTimeOffset utc) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(utc, Brussels).DateTime);

    public static string FormatLocal(DateTimeOffset utc) =>
        TimeZoneInfo.ConvertTime(utc, Brussels).ToString("dd/MM/yyyy 'à' HH:mm", CultureInfo.InvariantCulture);
}
