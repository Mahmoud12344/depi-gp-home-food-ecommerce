using depiR5gp.Models.Orders;
using depiR5gp.Models.Users;

namespace depiR5gp.Models.Support;

public class SupportCase
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int? OrderId { get; set; }
    public string Subject { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = SupportCategories.Other;
    public string Status { get; set; } = SupportCaseStatus.Open;
    public string RequesterRole { get; set; } = string.Empty;
    public bool AwaitingSupport { get; set; } = true;

    public int? AssignedAdminId { get; set; }
    public string? Decision { get; set; }          // "Resolved" | "Rejected"
    public string? DecisionNote { get; set; }
    public int? DecidedByUserId { get; set; }
    public DateTime? DecidedAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastActivityAt { get; set; }
    public DateTime? ClosedAt { get; set; }

    // Navigation Properties
    public virtual AppUser User { get; set; } = null!;
    public virtual AppUser? AssignedAdmin { get; set; }
    public virtual AppUser? DecidedByUser { get; set; }
    public virtual Order? Order { get; set; }
    public virtual ICollection<CaseMessage> Messages { get; set; } = new List<CaseMessage>();
    public virtual ICollection<SupportCaseStatusHistory> StatusHistory { get; set; } = new List<SupportCaseStatusHistory>();
}