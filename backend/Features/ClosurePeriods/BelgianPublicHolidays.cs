using Kineline.Api.Data.DTOs;

namespace Kineline.Api.Features.ClosurePeriods;

public static class BelgianPublicHolidays
{
    public const int MinimumYear = 1900;
    public const int MaximumYear = 9998;

    public static bool IsSupportedYear(int year) =>
        year >= MinimumYear && year <= MaximumYear;

    public static IReadOnlyList<DateOnly> GetDates(int year)
    {
        if (!IsSupportedYear(year))
            throw new ArgumentOutOfRangeException(nameof(year));

        var easterSunday = GetEasterSunday(year);
        return
        [
            new DateOnly(year, 1, 1),
            easterSunday.AddDays(1),
            new DateOnly(year, 5, 1),
            easterSunday.AddDays(39),
            easterSunday.AddDays(50),
            new DateOnly(year, 7, 21),
            new DateOnly(year, 8, 15),
            new DateOnly(year, 11, 1),
            new DateOnly(year, 11, 11),
            new DateOnly(year, 12, 25)
        ];
    }

    public static bool IsHoliday(DateOnly date) =>
        IsSupportedYear(date.Year) && GetDates(date.Year).Contains(date);

    public static bool IsHoliday(DateTimeOffset instant)
    {
        var brussels = TimeZoneInfo.FindSystemTimeZoneById("Europe/Brussels");
        var localDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, brussels).DateTime);
        return IsHoliday(localDate);
    }

    public static IReadOnlyList<ClosurePeriodResponse> GetClosurePeriods(int year)
    {
        var brussels = TimeZoneInfo.FindSystemTimeZoneById("Europe/Brussels");
        return GetDates(year)
            .Select(date => new ClosurePeriodResponse(
                -((date.Year * 10_000) + (date.Month * 100) + date.Day),
                ToUtcMidnight(date, brussels),
                ToUtcMidnight(date.AddDays(1), brussels),
                "Jour férié",
                true))
            .ToList();
    }

    public static DateTimeOffset ToUtcMidnight(DateOnly date, TimeZoneInfo zone)
    {
        var localMidnight = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(localMidnight, zone));
    }

    private static DateOnly GetEasterSunday(int year)
    {
        var a = year % 19;
        var b = year / 100;
        var c = year % 100;
        var d = b / 4;
        var e = b % 4;
        var f = (b + 8) / 25;
        var g = (b - f + 1) / 3;
        var h = (19 * a + b - d - g + 15) % 30;
        var i = c / 4;
        var k = c % 4;
        var l = (32 + (2 * e) + (2 * i) - h - k) % 7;
        var m = (a + (11 * h) + (22 * l)) / 451;
        var easterMonth = (h + l - (7 * m) + 114) / 31;
        var easterDay = ((h + l - (7 * m) + 114) % 31) + 1;
        return new DateOnly(year, easterMonth, easterDay);
    }
}
