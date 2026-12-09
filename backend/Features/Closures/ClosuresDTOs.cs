using System.ComponentModel.DataAnnotations;

namespace Kineline.Api.Features.Closures;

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
                "La date de fin doit être postérieure à la date de début.",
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

public enum ClosureError
{
    None,
    InvalidActivityId,
    InvalidDate,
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