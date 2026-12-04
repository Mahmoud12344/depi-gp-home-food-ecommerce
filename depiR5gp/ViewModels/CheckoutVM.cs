using System.ComponentModel.DataAnnotations;

namespace depiR5gp.ViewModels;

public sealed class CheckoutItemVM
{
    public int DishId { get; set; }
    public string DishName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal LineTotal => UnitPrice * Quantity;
    public List<string> SelectedOptions { get; set; } = [];
    public string? Note { get; set; }
}

public sealed class PickupSlotOptionVM
{
    public string Value { get; set; } = "ASAP";
    public string Label { get; set; } = "ASAP (Ready in ~45 mins)";
    public string DayGroup { get; set; } = "Immediate";
}

public sealed class CheckoutPageVM
{
    public string SubmissionToken { get; set; } = string.Empty;
    public int ChefProfileId { get; set; }
    public string KitchenName { get; set; } = string.Empty;
    public string KitchenAddress { get; set; } = string.Empty;
    public bool IsKitchenOpenNow { get; set; } = true;
    public string CustomerName { get; set; } = string.Empty;
    public string CustomerPhone { get; set; } = string.Empty;
    public string CustomerEmail { get; set; } = string.Empty;
    public string PickupSlot { get; set; } = "ASAP";
    public string? OrderNotes { get; set; }
    public string PaymentMethod { get; set; } = "card";
    public decimal Subtotal { get; set; }
    public int AvailablePointsBalance { get; set; }
    public int MaxRedeemablePoints { get; set; }
    public decimal MaxPointsDiscountEgp { get; set; }
    public int PointsCapPercent { get; set; } = 50;
    public bool UsePoints { get; set; }
    public List<CheckoutItemVM> Items { get; set; } = [];
    public List<PickupSlotOptionVM> PickupSlotOptions { get; set; } = [];
}

public sealed class CheckoutSubmitVM
{
    [Required]
    [StringLength(150)]
    public string CustomerName { get; set; } = string.Empty;

    [Required]
    [StringLength(40)]
    public string CustomerPhone { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    public string CustomerEmail { get; set; } = string.Empty;

    [StringLength(100)]
    public string PickupSlot { get; set; } = "ASAP";

    [StringLength(500)]
    public string? OrderNotes { get; set; }

    [Required]
    public string PaymentMethod { get; set; } = "card";

    public bool UsePoints { get; set; }

    [StringLength(64)]
    public string? SubmissionToken { get; set; }
}
