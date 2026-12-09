using System.ComponentModel.DataAnnotations;

namespace Kineline.Api.Data.DTOs;

public sealed class CreateClosurePeriodRequest
{
    [Required]
    public DateOnly? StartsOn { get; init; }

    [Required]
    public DateOnly? EndsOn { get; init; }

    [Required, StringLength(200, MinimumLength = 3)]
    public string Reason { get; init; } = "";
}

public sealed record ClosurePeriodResponse(
    int Id,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset EndsAtUtc,
    string Reason,
    bool IsPublicHoliday = false);

public sealed record CreateClosurePeriodResponse(
    ClosurePeriodResponse Period,
    int CancelledSessionCount);
