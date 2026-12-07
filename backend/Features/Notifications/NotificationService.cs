using Kineline.Api.Data;
using Kineline.Api.Data.Entities;
using Kineline.Api.Notifications;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Features.Notifications;

public sealed class NotificationService(ApplicationDbContext database) : INotificationService
{
    private const int RecentNotificationLimit = 20;

    public async Task<IReadOnlyList<NotificationDto>> GetRecentAsync(
        string userId,
        CancellationToken cancellationToken)
    {
        return await database.Notifications
            .AsNoTracking()
            .Where(notification => notification.UserId == userId)
            .OrderByDescending(notification => notification.CreatedAtUtc)
            .ThenByDescending(notification => notification.Id)
            .Take(RecentNotificationLimit)
            .Select(notification => new NotificationDto(
                notification.Id,
                notification.Title,
                notification.Message,
                notification.CreatedAtUtc,
                notification.ReadAtUtc))
            .ToListAsync(cancellationToken);
    }

    public Task<int> GetUnreadCountAsync(string userId, CancellationToken cancellationToken) =>
        database.Notifications.CountAsync(
            notification => notification.UserId == userId && notification.ReadAtUtc == null,
            cancellationToken);

    public async Task<bool> MarkAsReadAsync(
        int notificationId,
        string userId,
        CancellationToken cancellationToken)
    {
        var notification = await database.Notifications.SingleOrDefaultAsync(
            item => item.Id == notificationId && item.UserId == userId,
            cancellationToken);
        if (notification is null) return false;

        if (notification.ReadAtUtc is null)
        {
            notification.ReadAtUtc = DateTimeOffset.UtcNow;
            await database.SaveChangesAsync(cancellationToken);
        }

        return true;
    }

    public async Task CreateAsync(
        string userId,
        string title,
        string message,
        CancellationToken cancellationToken)
    {
        database.Notifications.Add(new Notification
        {
            UserId = userId,
            Title = title,
            Message = message,
            CreatedAtUtc = DateTimeOffset.UtcNow
        });
        await database.SaveChangesAsync(cancellationToken);
    }

    public async Task CreateForManagersAsync(
        string title,
        string message,
        CancellationToken cancellationToken)
    {
        var managerIds = await database.Users
            .Where(user => user.IsActive && database.UserRoles.Any(userRole =>
                userRole.UserId == user.Id
                && database.Roles.Any(role => role.Id == userRole.RoleId && role.Name == "Gestionnaire")))
            .Select(user => user.Id)
            .ToListAsync(cancellationToken);

        if (managerIds.Count == 0) return;

        var createdAtUtc = DateTimeOffset.UtcNow;
        database.Notifications.AddRange(managerIds.Select(userId => new Notification
        {
            UserId = userId,
            Title = title,
            Message = message,
            CreatedAtUtc = createdAtUtc
        }));
        await database.SaveChangesAsync(cancellationToken);
    }
}
