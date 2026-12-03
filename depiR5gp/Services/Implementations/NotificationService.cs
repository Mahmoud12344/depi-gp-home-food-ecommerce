using depiR5gp.Data;
using depiR5gp.Models.Messaging;
using depiR5gp.Models.Users;
using depiR5gp.Services.Interfaces;
using depiR5gp.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace depiR5gp.Services.Implementations;

public class NotificationService(ApplicationDbContext db, ILogger<NotificationService> logger) : INotificationService
{
    public async Task<NotificationFeedVM> GetFeedAsync(int userId, int take = 15)
    {
        var unread = await db.Notifications.AsNoTracking()
            .CountAsync(n => n.UserId == userId && !n.IsRead);

        var rows = await db.Notifications.AsNoTracking()
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id)
            .Take(take)
            .Select(n => new { n.Id, n.Type, n.Message, n.Link, n.IsRead, n.CreatedAt })
            .ToListAsync();

        return new NotificationFeedVM
        {
            Unread = unread,
            Items = rows.Select(n => new NotificationItemVM
            {
                Id = n.Id,
                Type = n.Type,
                Message = n.Message,
                Link = n.Link,
                IsRead = n.IsRead,
                // stored as UTC; mark the Kind so JSON gets a 'Z' and the browser converts to local time
                CreatedAt = DateTime.SpecifyKind(n.CreatedAt, DateTimeKind.Utc)
            }).ToList()
        };
    }

    public async Task<string?> OpenAsync(int userId, int notificationId)
    {
        var n = await db.Notifications.FirstOrDefaultAsync(x => x.Id == notificationId && x.UserId == userId);
        if (n is null) return null;

        if (!n.IsRead)
        {
            n.IsRead = true;
            await db.SaveChangesAsync();
        }
        return n.Link;
    }

    public Task MarkAllReadAsync(int userId)
        => db.Notifications
            .Where(n => n.UserId == userId && !n.IsRead)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true));

    public async Task NotifyAsync(int userId, string type, string message, string? link = null, CancellationToken cancellationToken = default)
    {
        if (userId <= 0 || string.IsNullOrWhiteSpace(message)) return;

        try
        {
            db.Notifications.Add(new Notification
            {
                UserId = userId,
                Type = Truncate(string.IsNullOrWhiteSpace(type) ? "System" : type.Trim(), 50),
                Message = Truncate(message.Trim(), 1000),
                Link = string.IsNullOrWhiteSpace(link) ? null : Truncate(link.Trim(), 500),
                IsRead = false,
                CreatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to persist notification for user {UserId} ({Type}).", userId, type);
        }
    }

    public async Task NotifyAdminsAsync(string type, string message, string? link = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(message)) return;

        try
        {
            var adminIds = await (
                from ur in db.UserRoles
                join r in db.Roles on ur.RoleId equals r.Id
                join u in db.Users on ur.UserId equals u.Id
                where r.Name == AppRoles.Admin && u.Status == UserStatus.Active
                select u.Id
            ).Distinct().ToListAsync(cancellationToken);

            if (adminIds.Count == 0) return;

            var cleanType = Truncate(string.IsNullOrWhiteSpace(type) ? "System" : type.Trim(), 50);
            var cleanMsg = Truncate(message.Trim(), 1000);
            var cleanLink = string.IsNullOrWhiteSpace(link) ? null : Truncate(link.Trim(), 500);
            var now = DateTime.UtcNow;

            foreach (var adminId in adminIds)
            {
                db.Notifications.Add(new Notification
                {
                    UserId = adminId,
                    Type = cleanType,
                    Message = cleanMsg,
                    Link = cleanLink,
                    IsRead = false,
                    CreatedAt = now
                });
            }

            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to persist admin notifications ({Type}).", type);
        }
    }

    private static string Truncate(string value, int maxLength)
        => value.Length <= maxLength ? value : value[..maxLength];
}