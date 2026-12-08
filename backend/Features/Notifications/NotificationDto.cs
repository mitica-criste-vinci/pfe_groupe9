namespace Kineline.Api.Notifications;

public sealed record NotificationDto(
    int Id,
    string Title,
    string Message,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? ReadAtUtc);

public sealed record UnreadNotificationCountDto(int UnreadCount);
