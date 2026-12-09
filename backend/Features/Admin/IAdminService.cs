using Kineline.Api.Data.DTOs;

namespace Kineline.Api.Services;

public enum RemoveParticipantResult
{
    Removed,
    NotFound,
    AlreadyCancelled,
    NotGuestReservation
}

public enum CancelClientReservationResult
{
    Cancelled,
    NotFound,
    NotClientReservation,
    AlreadyCancelled,
    SessionCancelled,
    SessionAlreadyStarted
}

public enum CancelSessionResult
{
    Cancelled,
    NotFound,
    AlreadyCancelled,
    AlreadyStarted
}

public enum AddParticipantResult
{
    Added,
    SessionNotFound,
    ClientNotFound,
    ClosurePeriod,
    SessionCancelled,
    SessionFull,
    AlreadyRegistered,
    NoValidSubscription,
    InvalidPaymentMethod,
    InvalidAmount
}

public sealed record AddParticipantOutcome(AddParticipantResult Result, int? ReservationId = null);

public interface IAdminService
{
    Task<SessionParticipantsResponse?> GetSessionParticipants(int sessionId, CancellationToken ct);

    Task<RemoveParticipantResult> RemoveParticipant(
        int reservationId, bool restoreCredit, string managerId, CancellationToken ct);

    Task<CancelClientReservationResult> CancelClientReservation(
        int reservationId, string managerId, CancellationToken ct);

    Task<CancelSessionResult> CancelSession(
        int sessionId, CancelSessionRequest request, string? managerId, CancellationToken ct);

    Task<IReadOnlyList<ClientSearchResponse>?> SearchClients(
        string search, int sessionId, CancellationToken ct);

    Task<AddParticipantOutcome> AddParticipant(
        int sessionId, AddParticipantRequest request, string managerId, CancellationToken ct);
}
