namespace depiR5gp.Models.Chefs;

public class ChefPublicReviewItemVM
{
    public string CustomerName { get; set; } = "Verified Customer";
    public int Rating { get; set; }
    public string? Comment { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class ChefSignatureDishVM
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public string ImageUrl { get; set; } = string.Empty;
    public string? CategoryName { get; set; }
    public bool IsAvailable { get; set; }
}

public class ChefProfileViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Bio { get; set; }
    public string? PhotoUrl { get; set; }
    public string? CoverBannerUrl { get; set; }
    public string? Address { get; set; }
    public string? Area { get; set; }
    public List<string> WorkingHours { get; set; } = new List<string>();
    public List<string> SpecialtyTags { get; set; } = new List<string>();
    public int TotalDishCount { get; set; }
    public List<ChefSignatureDishVM> SignatureDishes { get; set; } = new();
    public bool IsAcceptingOrders { get; set; }
    public bool IsOpenNow { get; set; }
    public bool CanPreOrder { get; set; }
    public string? NextAvailableSlotLabel { get; set; }
    public double AverageRating { get; set; }
    public int ReviewCount { get; set; }
    public List<ChefPublicReviewItemVM> Reviews { get; set; } = new();
}
