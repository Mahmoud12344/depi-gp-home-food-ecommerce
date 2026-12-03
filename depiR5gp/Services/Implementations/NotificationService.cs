using depiR5gp.Data;
using depiR5gp.Services.Interfaces;
using depiR5gp.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace depiR5gp.Services.Implementations;

public class NotificationService(ApplicationDbContext db) : INotificationService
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
}