using depiR5gp.Models.Users;

namespace depiR5gp.Models.Support;

public class SupportCaseStatusHistory
{
    public int Id { get; set; }
    public int SupportCaseId { get; set; }
    public string Status { get; set; } = string.Empty;
    public int? ChangedByUserId { get; set; }
    public string? Note { get; set; }
    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;

    public virtual SupportCase SupportCase { get; set; } = null!;
    public virtual AppUser? ChangedByUser { get; set; }
}