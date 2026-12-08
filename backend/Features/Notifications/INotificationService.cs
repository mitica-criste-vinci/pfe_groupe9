using Kineline.Api.Notifications;

namespace Kineline.Api.Features.Notifications;

public interface INotificationService
{
    Task<IReadOnlyList<NotificationDto>> GetRecentAsync(string userId, CancellationToken cancellationToken);
    Task<int> GetUnreadCountAsync(string userId, CancellationToken cancellationToken);
    Task<bool> MarkAsReadAsync(int notificationId, string userId, CancellationToken cancellationToken);
    Task CreateAsync(string userId, string title, string message, CancellationToken cancellationToken);
    Task CreateForManagersAsync(string title, string message, CancellationToken cancellationToken);
}
