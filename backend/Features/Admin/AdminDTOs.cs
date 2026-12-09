using Kineline.Api.Data.Entities;
using System.ComponentModel.DataAnnotations;

namespace Kineline.Api.Data.DTOs;

public sealed record ParticipantResponse(
    int ReservationId,
    string? UserId,
    string FirstName,
    string LastName,
    string Email,
    string? PaymentMethod,
    string? PaymentStatus,
    string? AttendanceStatus,
    int PartySize);

public sealed record SessionParticipantsResponse(
    int SessionId,
    string ActivityName,
    string? CoachName,
    DateTimeOffset StartsAtUtc,
    int DurationMinutes,
    int Capacity,
    SessionStatus Status,
    int ParticipantCount,
    IReadOnlyList<ParticipantResponse> Participants);

public sealed record UsableSubscriptionResponse(
    int Id,
    string PlanName,
    int CreditsRemaining,
    DateTimeOffset ExpiresAtUtc);

public sealed record ClientSearchResponse(
    string UserId,
    string FirstName,
    string LastName,
    string Email,
    IReadOnlyList<UsableSubscriptionResponse> Subscriptions);

public sealed class AddParticipantRequest
{
    [Required]
    public string UserId { get; init; } = "";

    [Required]
    public string PaymentMethod { get; init; } = "";

    public int? AmountCents { get; init; }
}

public sealed record AddParticipantResponse(int ReservationId);

public sealed class CancelSessionRequest
{
    [Required]
    [StringLength(500, MinimumLength = 3)]
    public string Reason { get; init; } = "";
}
