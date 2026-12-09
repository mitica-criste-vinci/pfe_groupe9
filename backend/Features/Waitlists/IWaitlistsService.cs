namespace Kineline.Api.Features.Waitlists;

public interface IWaitlistsService
{
    Task<List<WaitlistEntryDto>> GetMine(string userId, CancellationToken ct);
    Task<string?> Join(string userId, JoinWaitlistRequest request, CancellationToken ct);
    Task<string?> Restore(string userId, int id, CancellationToken ct);
    Task<bool> Cancel(string userId, int id, CancellationToken ct);
}
