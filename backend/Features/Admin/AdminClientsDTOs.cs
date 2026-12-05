using System.ComponentModel.DataAnnotations;

namespace Kineline.Api.Data.DTOs;

public sealed record ClientSummaryResponse(
    string UserId,
    string FirstName,
    string LastName,
    string Email);

public sealed record ClientSubscriptionResponse(
    int Id,
    string PlanName,
    string? ActivityName,
    DateTimeOffset PurchasedAtUtc,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset ExpiresAtUtc,
    int CreditsRemaining,
    int CreditsGranted);

public sealed record ClientReservationResponse(
    int ReservationId,
    int SessionId,
    string ActivityName,
    DateTimeOffset StartsAtUtc);

public sealed record ClientDetailResponse(
    string UserId,
    string FirstName,
    string LastName,
    string Email,
    IReadOnlyList<ClientSubscriptionResponse> Subscriptions,
    IReadOnlyList<ClientReservationResponse> UpcomingReservations);

public sealed class ExtendSubscriptionRequest
{
    [Range(1, 365)]
    public int Days { get; init; }
}

public sealed record ExtendSubscriptionResponse(int SubscriptionId, DateTimeOffset ExpiresAtUtc);