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