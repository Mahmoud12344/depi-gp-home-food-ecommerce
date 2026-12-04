using depiR5gp.Data;
using depiR5gp.Models.Chefs;
using Microsoft.EntityFrameworkCore;

namespace depiR5gp.ViewModels;

public class ChefPortalHeaderVM
{
    public int ChefProfileId { get; set; }
    public string ChefName { get; set; } = string.Empty;
    public string KitchenName { get; set; } = string.Empty;
    public string? PhotoUrl { get; set; }
    public string AreaName { get; set; } = string.Empty;
    public bool IsAcceptingOrders { get; set; }
    public string Status { get; set; } = "Pending";
    public int PendingOrdersCount { get; set; }
    public int PreparingOrdersCount { get; set; }
    public int ReadyOrdersCount { get; set; }
    public int ActiveOrdersCount => PendingOrdersCount + PreparingOrdersCount + ReadyOrdersCount;
    public int DishesCount { get; set; }
    public int ReviewsCount { get; set; }
    public decimal NetWalletEarnings { get; set; }

    public static async Task<ChefPortalHeaderVM> LoadAsync(ApplicationDbContext context, ChefProfile chef)
    {
        var chefUser = await context.Users
            .AsNoTracking()
            .Where(u => u.Id == chef.UserId)
            .Select(u => new { u.FirstName, u.LastName, u.ProfileImagePath })
            .FirstOrDefaultAsync();

        var chefFullName = chefUser is not null
            ? $"{chefUser.FirstName} {chefUser.LastName}".Trim()
            : string.Empty;
        var resolvedPhoto = !string.IsNullOrWhiteSpace(chef.PhotoUrl)
            ? chef.PhotoUrl
            : chefUser?.ProfileImagePath;

        var orderCounts = await context.Orders
            .AsNoTracking()
            .Where(o => o.ChefProfileId == chef.Id)
            .GroupBy(o => o.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync();

        var dishesCount = await context.Dishes
            .AsNoTracking()
            .CountAsync(d => d.ChefProfileId == chef.Id && !d.IsArchived);

        var reviewsCount = await context.Reviews
            .AsNoTracking()
            .CountAsync(r => r.ChefProfileId == chef.Id && r.ModerationStatus == "Approved");

        var netEarnings = await context.Orders
            .AsNoTracking()
            .Where(o => o.ChefProfileId == chef.Id && o.Status == "Completed")
            .SumAsync(o => (decimal?)(o.Total - o.CommissionAmount)) ?? 0m;

        return new ChefPortalHeaderVM
        {
            ChefProfileId = chef.Id,
            ChefName = !string.IsNullOrWhiteSpace(chefFullName) ? chefFullName : chef.KitchenName,
            KitchenName = chef.KitchenName,
            PhotoUrl = resolvedPhoto,
            AreaName = !string.IsNullOrWhiteSpace(chef.Area)
                ? PickupAreas.NameOf(chef.Area)
                : (chef.Address ?? string.Empty),
            IsAcceptingOrders = chef.IsAcceptingOrders,
            Status = chef.Status,
            PendingOrdersCount = orderCounts.Where(x => x.Status == "Pending").Sum(x => x.Count),
            PreparingOrdersCount = orderCounts.Where(x => x.Status == "Preparing" || x.Status == "Accepted").Sum(x => x.Count),
            ReadyOrdersCount = orderCounts.Where(x => x.Status == "Ready").Sum(x => x.Count),
            DishesCount = dishesCount,
            ReviewsCount = reviewsCount,
            NetWalletEarnings = netEarnings
        };
    }
}

public class ChefWorkingDayVM
{
    public byte DayOfWeek { get; set; } // 0=Sunday .. 6=Saturday
    public string DayName { get; set; } = string.Empty;
    public bool IsOpen { get; set; }
    public string OpenTime { get; set; } = "12:00";
    public string CloseTime { get; set; } = "22:00";
}

public class ChefWorkingHoursVM
{
    public List<ChefWorkingDayVM> Days { get; set; } = [];
}

public class ChefDocumentsVM
{
    public string KitchenName { get; set; } = string.Empty;
    public string Status { get; set; } = "Pending";
    public List<ChefDocument> Documents { get; set; } = [];
}

public class ChefDashboardPeriodVM
{
    public string Key { get; set; } = "30d";
    public string Label { get; set; } = "30 days";
    public decimal NetEarnings { get; set; }
    public decimal GrossSales { get; set; }
    public decimal PrevNetEarnings { get; set; }
    public int TotalOrders { get; set; }
    public int PrevTotalOrders { get; set; }
    public int CompletedOrders { get; set; }
    public decimal AverageOrderValue { get; set; }

    // Chart 1: Revenue & Net Earnings over time (line/area chart)
    public List<string> TimelineLabels { get; set; } = [];
    public List<decimal> TimelineNet { get; set; } = [];
    public List<decimal> TimelineGross { get; set; } = [];
    public List<int> TimelineOrders { get; set; } = [];

    // Chart 2: Orders by status (donut/pie chart)
    public List<StatusSliceVM> StatusBreakdown { get; set; } = [];

    // Chart 3: Top 5 best-selling dishes (horizontal bar chart)
    public List<TopDishStatVM> TopDishes { get; set; } = [];

    // Chart 4: Orders by day of week (vertical stacked bar chart)
    public List<WeekdayOrderStatVM> WeekdayOrders { get; set; } = [];
}

public class StatusSliceVM
{
    public string Label { get; set; } = string.Empty;
    public string Tone { get; set; } = "ink";
    public int Count { get; set; }
    public int Percent { get; set; }
}

public class TopDishStatVM
{
    public string DishName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal Revenue { get; set; }
}

public class WeekdayOrderStatVM
{
    public string Day { get; set; } = string.Empty;
    public int Completed { get; set; }
    public int Other { get; set; }
    public decimal Revenue { get; set; }
}

public class ChefDashboardVM
{
    public ChefPortalHeaderVM Header { get; set; } = new();
    public double AverageRating { get; set; }
    public int ReviewsCount { get; set; }
    public Dictionary<string, ChefDashboardPeriodVM> Periods { get; set; } = new();
}

public class ChefLiveOrderItemVM
{
    public string DishName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public string? Note { get; set; }
    public List<string> OptionLabels { get; set; } = [];
}

public class ChefLiveOrderCardVM
{
    public int OrderId { get; set; }
    public string Reference { get; set; } = string.Empty;
    public string Status { get; set; } = "Pending";
    public string CustomerName { get; set; } = string.Empty;
    public string PaymentMethod { get; set; } = "Cash";
    public string PaymentStatus { get; set; } = "Pending";
    public string? PickupSlot { get; set; }
    public decimal Total { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? HoldExpiresAtUtc =>
        string.Equals(PaymentMethod, "Card", StringComparison.OrdinalIgnoreCase)
        && string.Equals(PaymentStatus, "Authorized", StringComparison.OrdinalIgnoreCase)
            ? CreatedAt.AddDays(7)
            : null;
    public DateTime? ReadyAtUtc { get; set; }
    public bool CanForceComplete => Status == "Ready" && ReadyAtUtc.HasValue && (DateTime.UtcNow - ReadyAtUtc.Value) >= TimeSpan.FromHours(6);
    public List<ChefLiveOrderItemVM> Items { get; set; } = [];
}

public class ChefLiveOrdersVM
{
    public List<ChefLiveOrderCardVM> Orders { get; set; } = [];
}

public class ChefHistoryOrderRowVM
{
    public int OrderId { get; set; }
    public string Reference { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string DishSummary { get; set; } = string.Empty;
    public int TotalQuantity { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public decimal GrossTotal { get; set; }
    public decimal NetEarnings { get; set; }
    public string? CancellationReason { get; set; }
}

public class ChefOrderHistoryVM
{
    public string SelectedStatus { get; set; } = "all";
    public List<ChefHistoryOrderRowVM> Orders { get; set; } = [];
}

public class ChefReviewItemVM
{
    public int ReviewId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string DishSummary { get; set; } = string.Empty;
    public byte Rating { get; set; }
    public string? Comment { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class ChefReviewsTabVM
{
    public double AverageRating { get; set; }
    public int TotalReviewsCount { get; set; }
    public List<ChefReviewItemVM> Reviews { get; set; } = [];
}

public class ChefWalletLedgerRowVM
{
    public DateTime OccurredAt { get; set; }
    public string Reference { get; set; } = string.Empty;
    public string TypeLabel { get; set; } = string.Empty;
    public decimal? GrossAmount { get; set; }
    public decimal? CommissionAmount { get; set; }
    public decimal NetDelta { get; set; }
    public decimal RunningBalance { get; set; }
}

public class ChefWalletVM
{
    public decimal AvailableBalance { get; set; }
    public decimal DebtCarriedForward { get; set; }
    public decimal CardEarningsNet { get; set; }
    public decimal CashCommissionOwed { get; set; }
    public decimal CurrentMonthCommission { get; set; }
    public decimal EffectiveCommissionPercent { get; set; } = 15m;
    public decimal TotalDisbursed { get; set; }
    public bool HasPendingPayout { get; set; }
    public bool IsStripeOnboarded { get; set; }
    public string? LatestRejectedPayoutReason { get; set; }
    public List<ChefWalletLedgerRowVM> LedgerRows { get; set; } = [];
}
