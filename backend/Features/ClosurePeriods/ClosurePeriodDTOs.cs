using System.ComponentModel.DataAnnotations;

namespace Kineline.Api.Features.ClosurePeriods;

public sealed record ClosurePeriodFilters : IValidatableObject
{
    public int? ActivityId { get; set; }
    public DateOnly? StartDateInclusive { get; set; }
    public DateOnly? EndDateExclusive { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (StartDateInclusive is DateOnly start &&
            EndDateExclusive is DateOnly end &&
            start >= end)
            yield return new ValidationResult(
                "La date de fin doit être postérieure au début.",
                [nameof(EndDateExclusive)]);
    }
}

public sealed record ClosurePeriodDto(
    int Id,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset EndsAtUtc,
    string Reason,
    int[]? ActivityIds
);

public sealed record NewClosurePeriodDto(
    DateTimeOffset StartsAtUtc,
    DateTimeOffset EndsAtUtc,
    string Reason,
    int[]? ActivityIds
);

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

public sealed record AdminClosurePeriodCreationResult(
    CreateClosurePeriodResponse Response,
    bool Created);

public enum ClosureError
{
    None,
    InvalidActivityId,
    InvalidDate,
    InvalidEndDate,
    InvalidReason,
    CreationOverdue
}

public sealed record ClosureResponse<T>(T? Result, ClosureError Error) where T : class
{
    public static ClosureResponse<T> Success(T result)
    {
        return new ClosureResponse<T>(result, ClosureError.None);
    }

    public static ClosureResponse<T> Failure(ClosureError error)
    {
        return new ClosureResponse<T>(null, error);
    }
}
