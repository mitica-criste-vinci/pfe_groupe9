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

public enum AddParticipantResult
{
    Added,
    SessionNotFound,
    ClientNotFound,
    SessionCancelled,
    SessionFull,
    AlreadyRegistered,
    NoValidSubscription,
    InvalidPaymentMethod,
    InvalidAmount
}

public sealed record AddParticipantOutcome(AddParticipantResult Result, int? ReservationId = null);

public enum CancelSessionResult
{
    Cancelled,
    NotFound,
    AlreadyCancelled,
    AlreadyStarted,
    ReasonRequired
}

public sealed record CancelSessionOutcome(CancelSessionResult Result, int AffectedReservations = 0);

public interface IAdminService
{
    Task<SessionParticipantsResponse?> GetSessionParticipants(int sessionId, CancellationToken ct);

    Task<RemoveParticipantResult> RemoveParticipant(
        int reservationId, bool restoreCredit, string managerId, CancellationToken ct);

    Task<CancelClientReservationResult> CancelClientReservation(
        int reservationId, string managerId, CancellationToken ct);

    Task<IReadOnlyList<ClientSearchResponse>?> SearchClients(
        string search, int sessionId, CancellationToken ct);

    Task<CancelSessionOutcome> CancelSession(
        int sessionId, string reason, string managerId, CancellationToken ct);

    Task<AddParticipantOutcome> AddParticipant(
        int sessionId, AddParticipantRequest request, string managerId, CancellationToken ct);
}