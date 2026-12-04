namespace depiR5gp.ViewModels;

public class NotificationItemVM
{
    public int Id { get; set; }
    public string Type { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string? Link { get; set; }
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class NotificationFeedVM
{
    public int Unread { get; set; }
    public List<NotificationItemVM> Items { get; set; } = new();
}

public class NotificationHistoryVM
{
    public List<NotificationItemVM> Items { get; set; } = new();
    public string Filter { get; set; } = "all"; // "all" | "unread" | "read"
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public int TotalCount { get; set; }
    public int TotalPages { get; set; } = 1;
    public int AllCount { get; set; }
    public int UnreadCount { get; set; }
    public int ReadCount { get; set; }
}