using Kineline.Api.Data.Entities;
using System.ComponentModel.DataAnnotations;

namespace Kineline.Api.Data.DTOs;

public sealed record SessionFilters : IValidatableObject
{
    public int? ActivityId { get; set; }
    public DateOnly? StartDateInclusive { get; set; }
    public DateOnly? EndDateExclusive { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (StartDateInclusive is DateOnly start &&
            EndDateExclusive is DateOnly end &&
            start >= end)
        {
            yield return new ValidationResult(
                "La date de fin doit être postérieure à la date de début.",
                [nameof(EndDateExclusive)]);
        }
    }
}

public sealed record SessionResponse(
    int Id,
    string ActivityName,
    string? CoachName,
    DateTimeOffset StartsAtUtc,
    int DurationMinutes,
    int Capacity,
    int ReservedCount,
    SessionStatus Status,
    string? CancellationReason);

public sealed record SessionGenerationResponse(
    bool Success);

// public sealed class UpdateActivityRequest
// {
//     public int? Capacity { get; set; }
//     public int? DurationInMinutes { get; set; }
// }
//
// public sealed record ActivityResponse(string Code, string Name, int Capacity, int DurationInMinutes);