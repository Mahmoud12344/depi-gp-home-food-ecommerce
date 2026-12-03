using depiR5gp.ViewModels;

namespace depiR5gp.Services.Interfaces;

public interface INotificationService
{
    Task<NotificationFeedVM> GetFeedAsync(int userId, int take = 15);

    /// Marks the notification as read and returns its link (null if not found / not yours).
    Task<string?> OpenAsync(int userId, int notificationId);

    Task MarkAllReadAsync(int userId);
}