namespace depiR5gp.ViewModels.Support
{
    public class SupportCaseDetailsVM
    {
        public int Id { get; set; }
        public string Ticket => $"CASE-{Id}";
        public string Subject { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string RequesterRole { get; set; } = string.Empty;
        public string RequesterName { get; set; } = string.Empty;
        public int? OrderId { get; set; }
        public string? OrderReference { get; set; }
        public string? AssignedAdminName { get; set; }
        public string? Decision { get; set; }
        public string? DecisionNote { get; set; }
        public DateTime? DecidedAt { get; set; }
        public DateTime CreatedAt { get; set; }

        public List<SupportMessageVM> Messages { get; set; } = new();
        public List<SupportHistoryVM> History { get; set; } = new();

        public bool CanReply { get; set; }
        public bool CanReopen { get; set; }
        public bool CanTake { get; set; }
        public bool CanDecide { get; set; }
        public bool CanClose { get; set; }
    }
}
