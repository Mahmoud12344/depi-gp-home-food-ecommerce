namespace depiR5gp.ViewModels.Chat;

public class AdminConversationFilter
{
    public string? Q { get; set; }
    public string Scope { get; set; } = "all";      // all | people | messages
    public string Status { get; set; } = "all";     // all | active | empty
    public bool HasAttachments { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public string Sort { get; set; } = "newest";    // newest | oldest | messages

    public bool IsFiltered =>
        !string.IsNullOrWhiteSpace(Q) || Status != "all" || HasAttachments
        || From.HasValue || To.HasValue || Sort != "newest";
}