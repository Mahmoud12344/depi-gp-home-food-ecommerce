namespace depiR5gp.ViewModels.AdminDashboard;

public class AdminOrderSettlementRowVM
{
    public int OrderId { get; set; }
    public string Reference { get; set; } = string.Empty;
    public int ChefProfileId { get; set; }
    public string KitchenName { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public string Status { get; set; } = string.Empty;
    public string PaymentMethod { get; set; } = string.Empty;
    public string PaymentChannelLabel => string.Equals(PaymentMethod, "Cash", StringComparison.OrdinalIgnoreCase)
        ? "Cash on Pickup Counter"
        : "Stripe Card (Online Payment)";
    public string SettlementStatusLabel => string.Equals(Status, "Completed", StringComparison.OrdinalIgnoreCase)
        ? "Settled to Chef Wallet"
        : $"In Progress ({Status})";
    public decimal GrossAmount { get; set; }
    public decimal CommissionRatePercent { get; set; }
    public decimal CommissionAmount { get; set; }
    public decimal NetChefPayable => Math.Max(0m, GrossAmount - CommissionAmount);
}

public class AdminChefPayoutOptionVM
{
    public int ChefProfileId { get; set; }
    public string KitchenName { get; set; } = string.Empty;
    public decimal CardEarningsNet { get; set; }
    public decimal CashCommissionOwed { get; set; }
    public decimal TotalDisbursed { get; set; }
    public decimal PendingRequestedAmount { get; set; }
    public decimal EligibleBalance { get; set; }
    public decimal DebtCarriedForward { get; set; }
    public bool IsStripeOnboarded { get; set; }
}

public class AdminPayoutLogRowVM
{
    public int PayoutId { get; set; }
    public int ChefProfileId { get; set; }
    public string KitchenName { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string ChannelLabel { get; set; } = "Stripe Connect";
    public string ReferenceNote { get; set; } = string.Empty;
    public string Status { get; set; } = "Completed";
    public string? StripeTransferId { get; set; }
    public string? RejectionReason { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class AdminOrdersSettlementPageVM
{
    public decimal EffectiveCommissionPercent { get; set; } = 15m;
    public List<AdminOrderSettlementRowVM> Orders { get; set; } = [];
    public decimal TotalGrossGmv => Orders.Sum(o => o.GrossAmount);
    public decimal TotalCommission => Orders.Sum(o => o.CommissionAmount);
    public decimal TotalNetPayable => Orders.Sum(o => o.NetChefPayable);
}

public class AdminPayoutsPageVM
{
    public decimal EffectiveCommissionPercent { get; set; } = 15m;
    public decimal TotalEligibleLiabilities => ChefPayoutOptions.Sum(c => c.EligibleBalance);
    public decimal TotalCarriedDebt => ChefPayoutOptions.Sum(c => c.DebtCarriedForward);
    public decimal TotalCashCommissionOwed => ChefPayoutOptions.Sum(c => c.CashCommissionOwed);
    public List<AdminChefPayoutOptionVM> ChefPayoutOptions { get; set; } = [];
    public List<AdminPayoutLogRowVM> PayoutHistory { get; set; } = [];
}

public class AdminDashboardVM
{
    public string DateRangeKey { get; set; } = "month";
    public string DateRangeLabel { get; set; } = "This Month";
    public decimal EffectiveCommissionRate { get; set; } = 0.15m;
    public decimal EffectiveCommissionPercent => Math.Round(EffectiveCommissionRate * 100m, 2);

    // Row 1: Revenue & Order Summary Cards
    public decimal GrossRevenue { get; set; }
    public decimal PlatformCommission { get; set; }
    public decimal AllTimeRevenue { get; set; }
    public int AllTimeOrdersCount { get; set; }

    public int TotalOrders { get; set; }
    public int DeliveredOrdersCount { get; set; }
    public int PendingOrdersCount { get; set; }

    // Row 2: Platform Health KPI Cards
    public int TotalUsers { get; set; }
    public int ActiveKitchensCount { get; set; }
    public int PendingApplicationsCount { get; set; }
    public int TotalDishesCount { get; set; }

    // Row 5: Financial Breakdown & Modal Data
    public decimal CardPaymentsTotal { get; set; }
    public decimal CashCollectionsTotal { get; set; }
    public decimal ChefPayoutLiabilities { get; set; }
    public decimal TotalCarriedDebt => ChefPayoutOptions.Sum(c => c.DebtCarriedForward);
    public List<AdminChefPayoutOptionVM> ChefPayoutOptions { get; set; } = [];
    public List<AdminPayoutLogRowVM> RecentPayouts { get; set; } = [];
    public List<AdminOrderSettlementRowVM> RecentSettlementOrders { get; set; } = [];

    // Row 3 & 4: Chart.js Datasets
    public List<string> RevenueLabels { get; set; } = [];
    public List<decimal> RevenueValues { get; set; } = [];

    public List<string> TopKitchenNames { get; set; } = [];
    public List<decimal> TopKitchenRevenues { get; set; } = [];
    public List<int> TopKitchenOrderCounts { get; set; } = [];
}
