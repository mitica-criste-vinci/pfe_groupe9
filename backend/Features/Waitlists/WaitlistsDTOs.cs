using Kineline.Api.Data.Entities;
namespace Kineline.Api.Features.Waitlists;

public sealed record WhitlistDto(
    int Id,
    int SessionId,
    string userId,
    DateTimeOffset CreatedAt,
    WaitlistEntryStatus status
);