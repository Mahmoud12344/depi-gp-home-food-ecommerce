using System.Globalization;
using depiR5gp.Models.Chefs;
using depiR5gp.Models.Users;
using depiR5gp.Repositories.Interfaces;

namespace depiR5gp.Services;

public class ChefProfileService : IChefProfileService
{
    private static readonly string[] DayNames =
    [
        "Sunday",
        "Monday",
        "Tuesday",
        "Wednesday",
        "Thursday",
        "Friday",
        "Saturday"
    ];

    private const string DefaultCoverBanner = "/images/dishes/baladi-duck-molokhia.jpg";

    private readonly IUnitOfWork _unitOfWork;

    public ChefProfileService(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<ChefProfileViewModel?> GetChefProfileAsync(int id)
    {
        var profile = await _unitOfWork.Chefs.GetByIdWithDetailsAsync(id);

        if (profile == null || profile.Status != "Approved" || profile.User?.Status != UserStatus.Active)
        {
            return null;
        }

        var approvedReviews = profile.Reviews
            .Where(r => r.ModerationStatus == "Approved")
            .OrderByDescending(r => r.CreatedAt)
            .ToList();

        double averageRating = approvedReviews.Count > 0
            ? Math.Round(approvedReviews.Average(r => (double)r.Rating), 1)
            : 0;

        var formattedHours = profile.WorkingHours
            .OrderBy(w => w.DayOfWeek)
            .Select(w =>
            {
                string dayName = w.DayOfWeek >= 0 && w.DayOfWeek < DayNames.Length
                    ? DayNames[w.DayOfWeek]
                    : $"Day {w.DayOfWeek}";
                string openFormatted = DateTime.Today.Add(w.OpenTime.ToTimeSpan()).ToString("h:mm tt", CultureInfo.InvariantCulture);
                string closeFormatted = DateTime.Today.Add(w.CloseTime.ToTimeSpan()).ToString("h:mm tt", CultureInfo.InvariantCulture);
                return $"{dayName}: {openFormatted} – {closeFormatted}";
            })
            .ToList();

        bool isOpenNow = ChefAvailabilityHelper.IsOpenForAsap(profile);
        bool canPreOrder = !isOpenNow && ChefAvailabilityHelper.CanSchedulePreOrder(profile);
        string? nextSlotLabel = canPreOrder ? ChefAvailabilityHelper.GetNextAvailableSlotLabel(profile) : null;

        var activeDishes = profile.Dishes
            .OrderByDescending(d => d.IsAvailable)
            .ThenByDescending(d => !string.IsNullOrWhiteSpace(d.ImageUrl))
            .ThenBy(d => d.Id)
            .ToList();

        var signatureDishes = activeDishes
            .Take(3)
            .Select(d => new ChefSignatureDishVM
            {
                Id = d.Id,
                Name = d.Name,
                Price = d.Price,
                ImageUrl = !string.IsNullOrWhiteSpace(d.ImageUrl) ? d.ImageUrl : DefaultCoverBanner,
                CategoryName = d.Cuisine?.Name ?? d.Category?.Name,
                IsAvailable = d.IsAvailable
            })
            .ToList();

        var coverBannerUrl = activeDishes
            .Select(d => d.ImageUrl)
            .FirstOrDefault(url => !string.IsNullOrWhiteSpace(url))
            ?? DefaultCoverBanner;

        var specialtyTags = activeDishes
            .SelectMany(d => new[] { d.Cuisine?.Name, d.Category?.Name })
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Select(t => t!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(5)
            .ToList();

        if (specialtyTags.Count == 0)
        {
            specialtyTags = ["Homemade Recipes", "Cooked to Order", "Direct Kitchen Pickup"];
        }

        var formattedArea = !string.IsNullOrWhiteSpace(profile.Area)
            ? PickupAreas.NameOf(profile.Area)
            : null;

        return new ChefProfileViewModel
        {
            Id = profile.Id,
            Name = !string.IsNullOrEmpty(profile.KitchenName)
                ? profile.KitchenName
                : $"{profile.User?.FirstName} {profile.User?.LastName}".Trim(),
            Bio = profile.Bio,
            PhotoUrl = profile.PhotoUrl,
            CoverBannerUrl = coverBannerUrl,
            Address = profile.Address,
            Area = formattedArea,
            WorkingHours = formattedHours,
            SpecialtyTags = specialtyTags,
            TotalDishCount = activeDishes.Count,
            SignatureDishes = signatureDishes,
            IsAcceptingOrders = isOpenNow,
            IsOpenNow = isOpenNow,
            CanPreOrder = canPreOrder,
            NextAvailableSlotLabel = nextSlotLabel,
            AverageRating = averageRating,
            ReviewCount = approvedReviews.Count,
            Reviews = approvedReviews.Select(r => new ChefPublicReviewItemVM
            {
                CustomerName = r.User != null
                    ? $"{r.User.FirstName} {r.User.LastName}".Trim()
                    : "Verified Customer",
                Rating = r.Rating,
                Comment = r.Comment,
                CreatedAt = r.CreatedAt
            }).ToList()
        };
    }
}
