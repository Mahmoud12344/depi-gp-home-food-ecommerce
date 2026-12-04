namespace depiR5gp.ViewModels.Support
{
    public class AdminSupportQueueVM
    {
        public List<SupportCaseListItemVM> Items { get; set; } = new();
        public Dictionary<string, int> Counts { get; set; } = new();
        public string Status { get; set; } = "active";
        public string? Role { get; set; }
        public string? Search { get; set; }
    }
}
