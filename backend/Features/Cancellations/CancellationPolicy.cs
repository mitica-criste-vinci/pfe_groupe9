using System.Globalization;

namespace Kineline.Api.Services;

public static class CancellationPolicy
{
    private static readonly TimeZoneInfo Brussels = TimeZoneInfo.FindSystemTimeZoneById("Europe/Brussels");

    // Une séance qui commence avant 12h est un cours du matin : annulation avant 18h la veille.
    // Sinon c'est un cours du soir : annulation avant 12h le jour même.
    private static readonly TimeOnly MorningSessionBefore = new(12, 0);
    private static readonly TimeOnly MorningSessionDeadline = new(18, 0);
    private static readonly TimeOnly EveningSessionDeadline = new(12, 0);

    public static DateTimeOffset DeadlineFor(DateTimeOffset sessionStartsAtUtc)
    {
        var local = TimeZoneInfo.ConvertTime(sessionStartsAtUtc, Brussels);
        var date = DateOnly.FromDateTime(local.DateTime);
        var isMorningSession = TimeOnly.FromDateTime(local.DateTime) < MorningSessionBefore;

        var deadlineDate = isMorningSession ? date.AddDays(-1) : date;
        var deadlineTime = isMorningSession ? MorningSessionDeadline : EveningSessionDeadline;
        var localDeadline = deadlineDate.ToDateTime(deadlineTime, DateTimeKind.Unspecified);
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(localDeadline, Brussels));
    }

    public static string FormatLocal(DateTimeOffset utc) =>
        TimeZoneInfo.ConvertTime(utc, Brussels).ToString("dd/MM/yyyy 'à' HH:mm", CultureInfo.InvariantCulture);
}