using depiR5gp.Models.Users;

namespace depiR5gp.Models.Support;

public static class SupportCaseStatus
{
    public const string Open = "Open";
    public const string InReview = "InReview";
    public const string WaitingForUser = "WaitingForUser";
    public const string Resolved = "Resolved";
    public const string Rejected = "Rejected";
    public const string Closed = "Closed";

    public static readonly string[] All = [Open, InReview, WaitingForUser, Resolved, Rejected, Closed];
    public static readonly string[] Active = [Open, InReview, WaitingForUser];

    public static string Label(string s) => s switch
    {
        InReview => "In Review",
        WaitingForUser => "Info Requested",
        _ => s
    };

    public static string Badge(string s) => s switch
    {
        Open => "bg-amber-100 text-amber-900 border-amber-300 dark:bg-amber-950 dark:text-amber-200",
        InReview => "bg-purple-100 text-purple-900 border-purple-300 dark:bg-purple-950 dark:text-purple-200",
        WaitingForUser => "bg-sky-100 text-sky-900 border-sky-300 dark:bg-sky-950 dark:text-sky-200",
        Resolved => "bg-emerald-100 text-emerald-900 border-emerald-300 dark:bg-emerald-950 dark:text-emerald-200",
        Rejected => "bg-rose-100 text-rose-900 border-rose-300 dark:bg-rose-950 dark:text-rose-200",
        _ => "bg-neutral-100 text-neutral-800 border-neutral-300 dark:bg-neutral-800 dark:text-neutral-200"
    };
}

public static class SupportCategories
{
    public const string Other = "other";

    private static readonly (string Key, string Label)[] CustomerList =
    [
        ("order_issue", "Order Pickup or Readiness Delay"),
        ("food_quality", "Food Quality & Packaging"),
        ("refund_payment", "Payments, Card Reversals & Refunds"),
        ("account", "Account & Verification"),
        (Other, "General Platform Inquiry")
    ];

    private static readonly (string Key, string Label)[] ChefList =
    [
        ("payout", "Earnings & Payouts"),
        ("order_dispute", "Order Dispute"),
        ("chef_verification", "Kitchen Verification & Documents"),
        ("technical", "Technical Problem"),
        ("report_customer", "Report a Customer"),
        (Other, "Other")
    ];

    public static IReadOnlyList<(string Key, string Label)> For(string role)
        => role == AppRoles.Chef ? ChefList : CustomerList;

    public static bool IsValid(string role, string? key) => For(role).Any(c => c.Key == key);

    public static string Label(string key)
        => CustomerList.Concat(ChefList).FirstOrDefault(c => c.Key == key).Label ?? key;
}