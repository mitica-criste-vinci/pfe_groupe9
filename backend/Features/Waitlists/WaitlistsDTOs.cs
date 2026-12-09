using System.ComponentModel.DataAnnotations;
using Kineline.Api.Data.Entities;

namespace Kineline.Api.Features.Waitlists;

public sealed record JoinWaitlistRequest(
    int SessionId, [Range(1, 16)] int PartySize, string PaymentMethod);

public sealed record WaitlistEntryDto(
    int Id, int SessionId, string ActivityName, DateTimeOffset StartsAtUtc,
    int PartySize, string PaymentMethod, WaitlistEntryStatus Status, bool CanRestore);
