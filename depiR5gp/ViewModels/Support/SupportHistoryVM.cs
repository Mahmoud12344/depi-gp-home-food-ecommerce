namespace depiR5gp.ViewModels.Support
{
    public class SupportHistoryVM
    {
        public string Status { get; set; } = string.Empty;
        public string? Note { get; set; }
        public string ChangedByName { get; set; } = string.Empty;
        public DateTime ChangedAt { get; set; }
    }
}
