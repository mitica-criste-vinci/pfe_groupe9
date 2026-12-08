namespace Kineline.Api.Services;

/// <summary>
/// Annulation d’une séance faute de participants : si, au moment du contrôle, la séance compte
/// 6 participants ou moins, elle est annulée.
/// - cours du matin (avant 13h) : contrôle la veille à 20h ;
/// - cours de l’après-midi et du soir : contrôle 4 heures avant le début.
/// </summary>
public static class LowAttendancePolicy
{
    public const int MaximumParticipantsToCancel = 6;
    public const string Reason = "Nombre de participants insuffisant";

    private static readonly TimeZoneInfo Brussels = TimeZoneInfo.FindSystemTimeZoneById("Europe/Brussels");
    private static readonly TimeOnly AfternoonStartsAt = new(13, 0);
    private static readonly TimeOnly MorningCheckTime = new(20, 0);
    private static readonly TimeSpan AfternoonAndEveningNotice = TimeSpan.FromHours(4);

    public static DateTimeOffset CheckTimeFor(DateTimeOffset sessionStartsAtUtc)
    {
        var local = TimeZoneInfo.ConvertTime(sessionStartsAtUtc, Brussels);
        if (TimeOnly.FromDateTime(local.DateTime) >= AfternoonStartsAt)
            return sessionStartsAtUtc - AfternoonAndEveningNotice;

        var previousEvening = DateOnly.FromDateTime(local.DateTime).AddDays(-1).ToDateTime(MorningCheckTime, DateTimeKind.Unspecified);
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(previousEvening, Brussels));
    }
}
