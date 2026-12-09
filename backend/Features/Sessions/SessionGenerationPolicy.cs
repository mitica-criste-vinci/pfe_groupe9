namespace Kineline.Api.Services;

internal static class SessionGenerationPolicy
{
    internal const int MonthsAhead = 3;

    internal static DateOnly EndExclusive(DateOnly today) => today.AddMonths(MonthsAhead);
}
