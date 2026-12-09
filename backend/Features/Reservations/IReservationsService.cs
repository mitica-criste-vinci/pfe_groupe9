using Kineline.Api.Data.DTOs;

namespace Kineline.Api.Services;

public interface IReservationsService
{
    Task<ReservationOptionsResponse?> GetOptions(int sessionId, string? userId, CancellationToken ct);

    Task<IReadOnlyList<MyReservationResponse>> GetMine(string userId, CancellationToken ct);

    Task<CancelMineResult> CancelMine(int reservationId, string userId, CancellationToken ct);

    Task<CreateReservationResult> Create(
        CreateReservationRequest request, string? userId, CancellationToken ct);
}

public enum CancelMineError
{
    Cancelled,
    NotFound,
    AlreadyCancelled,
    SessionCancelled,
    SessionAlreadyStarted
}

public sealed record CancelMineResult(
    CancelMineError Error, DateTimeOffset? DeadlineUtc = null, bool CreditLost = false);

public enum CreateReservationError
{
    None,
    SessionNotFound,
    SessionUnavailable,
    BookingClosed,
    SessionFull,
    AlreadyReserved,
    AccountInactive,
    InvalidPaymentMethod,
    NoValidSubscription,
    ClosurePeriod,
    GuestDetailsRequired,
    InvalidPartySize,
    InvitationsRequireSubscription
}

public sealed record CreateReservationResult(
    CreateReservationError Error,
    CreateReservationResponse? Response = null,
    string? Message = null);
