namespace depiR5gp.ViewModels.Support
{
    public class NewSupportCaseVM
    {
        public CreateSupportCaseVM Input { get; set; } = new();
        public List<(string Key, string Label)> Categories { get; set; } = new();
        public List<SupportOrderOptionVM> Orders { get; set; } = new();
    }
}
