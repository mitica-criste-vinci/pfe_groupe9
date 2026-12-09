namespace Kineline.Api.Services;

/// <summary>
/// Annulation d’une séance faute de participants : si, au moment du contrôle, la séance compte
/// 6 participants ou moins, elle est annulée.
/// - cours du matin (jusqu’au cours de 13h45) : contrôle la veille à 20h ;
/// - cours du soir : contrôle 4 heures avant le début.
/// </summary>
public static class LowAttendancePolicy
{
    public const int MaximumParticipantsToCancel = 6;
    public const string Reason = "Nombre de participants insuffisant";

    private static readonly TimeOnly MorningCheckTime = new(20, 0);
    private static readonly TimeSpan EveningNotice = TimeSpan.FromHours(4);

    public static DateTimeOffset CheckTimeFor(DateTimeOffset sessionStartsAtUtc) =>
        CancellationPolicy.IsMorningSession(sessionStartsAtUtc)
            ? CancellationPolicy.AtLocal(CancellationPolicy.LocalDate(sessionStartsAtUtc).AddDays(-1), MorningCheckTime)
            : sessionStartsAtUtc - EveningNotice;
}
