using Kineline.Api.Data.DTOs;

namespace Kineline.Api.Services;

public interface IReservationsService
{
    Task<ReservationOptionsResponse?> GetOptions(int sessionId, string? userId, CancellationToken ct);

    Task<IReadOnlyList<MyReservationResponse>> GetMine(string userId, CancellationToken ct);

    Task<CreateReservationResult> Create(
        CreateReservationRequest request, string? userId, CancellationToken ct);
}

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
    GuestDetailsRequired,
    InvalidPartySize
}

public sealed record CreateReservationResult(
    CreateReservationError Error,
    CreateReservationResponse? Response = null);
