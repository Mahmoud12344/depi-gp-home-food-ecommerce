using depiR5gp.ViewModels;

namespace depiR5gp.Services.Interfaces;

public interface INotificationService
{
    Task<NotificationFeedVM> GetFeedAsync(int userId, int take = 15);

    /// Marks the notification as read and returns its link (null if not found / not yours).
    Task<string?> OpenAsync(int userId, int notificationId);

    Task<bool> MarkReadAsync(int userId, int notificationId);

    Task MarkAllReadAsync(int userId);

    Task<NotificationHistoryVM> GetHistoryAsync(int userId, string filter = "all", int page = 1, int pageSize = 20);

    Task<int> ClearReadAsync(int userId);

    /// Creates a notification for a single user. Never throws on transient failure.
    Task NotifyAsync(int userId, string type, string message, string? link = null, CancellationToken cancellationToken = default);

    /// Creates a notification for all active Admin users. Never throws on transient failure.
    Task NotifyAdminsAsync(string type, string message, string? link = null, CancellationToken cancellationToken = default);
}