namespace depiR5gp.ViewModels;

public class PlatformPoliciesVM
{
    public decimal CommissionRatePercent { get; set; } = 15m;
    public int RefundWindowHours { get; set; } = 24;
    public int PointsCapPercent { get; set; } = 50;
    public int EgpPerPointEarned { get; set; } = 10;
    public decimal EgpValuePerPoint { get; set; } = 0.20m;
    public DateTime LastUpdatedUtc { get; set; } = DateTime.UtcNow;
    public string ActiveAudience { get; set; } = "customer";
}
