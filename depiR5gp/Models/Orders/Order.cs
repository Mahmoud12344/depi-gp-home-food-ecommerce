using depiR5gp.Models.Chefs;
using depiR5gp.Models.Payments;
using depiR5gp.Models.Refunds;
using depiR5gp.Models.ReviewsLoyalty;
using depiR5gp.Models.Support;
using depiR5gp.Models.Users;

namespace depiR5gp.Models.Orders;

public class Order
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int ChefProfileId { get; set; }
    public string Status { get; set; } = "Pending";
    public string PaymentMethod { get; set; } = "Cash";
    public string PaymentStatus { get; set; } = "Pending";
    public string Reference { get; set; } = string.Empty;
    public string? SubmissionToken { get; set; }
    public decimal Subtotal { get; set; }
    public decimal PointsDiscount { get; set; } = 0.00m;
    public decimal Total { get; set; }
    public decimal CommissionRate { get; set; } = 0.1500m;
    public decimal CommissionAmount { get; set; } = 0.00m;
    public string DeliveryAddress { get; set; } = string.Empty;
    public string? CustomerName { get; set; }
    public string? CustomerPhone { get; set; }
    public string? PickupSlot { get; set; }
    public string? OrderNotes { get; set; }
    public string? CancellationReason { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Appends an immutable OrderStatus ledger row and updates the cached Order.Status column.
    /// </summary>
    public OrderStatusHistory AppendStatusEvent(
        string nextStatus,
        int? changedByUserId = null,
        string? note = null,
        string? stripeEventId = null,
        DateTime? changedAtUtc = null)
    {
        Status = nextStatus;
        var entry = new OrderStatusHistory
        {
            OrderId = Id,
            ChangedByUserId = changedByUserId,
            EventKind = "OrderStatus",
            Status = nextStatus,
            StripeEventId = stripeEventId,
            Note = note,
            ChangedAt = changedAtUtc ?? DateTime.UtcNow
        };
        StatusHistories.Add(entry);
        return entry;
    }

    /// <summary>
    /// Appends an immutable Payment ledger row and updates the cached Order.PaymentStatus column.
    /// </summary>
    public OrderStatusHistory AppendPaymentEvent(
        string paymentStatus,
        int? changedByUserId = null,
        string? note = null,
        string? stripeEventId = null,
        DateTime? changedAtUtc = null)
    {
        PaymentStatus = paymentStatus;
        var entry = new OrderStatusHistory
        {
            OrderId = Id,
            ChangedByUserId = changedByUserId,
            EventKind = "Payment",
            Status = paymentStatus,
            StripeEventId = stripeEventId,
            Note = note,
            ChangedAt = changedAtUtc ?? DateTime.UtcNow
        };
        StatusHistories.Add(entry);
        return entry;
    }

    // Navigation Properties
    public virtual AppUser User { get; set; } = null!;
    public virtual ChefProfile ChefProfile { get; set; } = null!;
    public virtual Payment? Payment { get; set; }
    public virtual Review? Review { get; set; }
    public virtual ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();
    public virtual ICollection<OrderStatusHistory> StatusHistories { get; set; } = new List<OrderStatusHistory>();
    public virtual ICollection<RefundRequest> RefundRequests { get; set; } = new List<RefundRequest>();
    public virtual ICollection<LedgerEntry> LedgerEntries { get; set; } = new List<LedgerEntry>();
    public virtual ICollection<PointsLedger> PointsLedgerEntries { get; set; } = new List<PointsLedger>();
    public virtual ICollection<SupportCase> SupportCases { get; set; } = new List<SupportCase>();
}

