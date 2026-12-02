namespace depiR5gp.ViewModels.Support
{
    public class SupportCaseListItemVM
    {
        public int Id { get; set; }
        public string Subject { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string RequesterRole { get; set; } = string.Empty;
        public string RequesterName { get; set; } = string.Empty;
        public string? OrderReference { get; set; }
        public bool AwaitingSupport { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime LastActivityAt { get; set; }
        public string Ticket => $"CASE-{Id}";
    }
}
