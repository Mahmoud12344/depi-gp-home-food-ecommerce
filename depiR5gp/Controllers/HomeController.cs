using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using depiR5gp.Data;
using depiR5gp.Models;
using depiR5gp.Models.Chefs;
using depiR5gp.Models.Users;
using depiR5gp.Repositories.Implementations;
using depiR5gp.Services.Interfaces;

namespace depiR5gp.Controllers;

public sealed record HomeFeaturedChefItem(
    int Id,
    string KitchenName,
    string ChefName,
    string? Bio,
    string? PhotoUrl,
    string AreaName,
    string? WorkingHoursSummary,
    bool IsAcceptingOrders,
    double Rating,
    int ReviewCount);

public sealed record HomeCustomerReviewItem(
    string CustomerName,
    string KitchenName,
    int ChefProfileId,
    byte Rating,
    string? Comment);

public sealed record HomeCarouselDishItem(
    int Id,
    string Name,
    string KitchenName,
    string AreaName,
    decimal Price,
    decimal? OriginalPrice,
    double Rating,
    int ReviewCount,
    string ImageUrl);

public class HomeController(
    IChefService chefService,
    IDishService dishService,
    ApplicationDbContext context) : Controller
{
    public async Task<IActionResult> Index()
    {
        if (User.Identity?.IsAuthenticated == true && User.IsInRole(AppRoles.Chef))
        {
            if (int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int userId) && userId > 0)
            {
                var chefProfile = await chefService.GetChefApplicationStatusAsync(userId);
                if (chefProfile is null) return RedirectToAction("Onboarding", "Chefs");
                if (chefProfile.Status != "Approved") return RedirectToAction("Index", "Dashboard");
            }
            return RedirectToAction("Index", "ChefDashboard");
        }

        try
        {
            var visibleDishesQuery = context.Dishes
                .AsNoTracking()
                .Where(d => !d.IsArchived
                            && d.IsAvailable
                            && d.ChefProfile.Status == "Approved"
                            && d.ChefProfile.User.Status == UserStatus.Active);

            // Real category counts matching DishRepository.SearchAsync slug filters
            ViewBag.CategoryCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            {
                ["egyptian"] = await visibleDishesQuery.CountAsync(d => d.Cuisine.Name.Contains("Egyptian") || d.Category.Name.Contains("Egyptian")),
                ["tagines"] = await visibleDishesQuery.CountAsync(d => d.Name.Contains("Tagine") || (d.Description != null && d.Description.Contains("tagine")) || d.Category.Name.Contains("Tagine") || d.ChefProfile.KitchenName.Contains("Casserole")),
                ["bakery"] = await visibleDishesQuery.CountAsync(d => d.Category.Name.Contains("Bakery") || d.Cuisine.Name.Contains("Bakery") || d.Name.Contains("Feteer") || d.Name.Contains("Hawawshi") || d.ChefProfile.KitchenName.Contains("Bakery")),
                ["alexandrian"] = await visibleDishesQuery.CountAsync(d => d.Cuisine.Name.Contains("Alexandrian") || d.Cuisine.Name.Contains("Seafood") || d.Name.Contains("Alexandrian") || d.Category.Name.Contains("Seafood")),
                ["desserts"] = await visibleDishesQuery.CountAsync(d => d.Category.Name.Contains("Dessert") || d.Category.Name.Contains("Sweet") || d.Cuisine.Name.Contains("Dessert") || d.Cuisine.Name.Contains("Patisserie") || d.Name.Contains("Om Ali"))
            };

            // Real carousel dishes with ratings, kitchen names, and optional discounts
            var rawCarouselDishes = await visibleDishesQuery
                .Select(d => new
                {
                    d.Id,
                    d.Name,
                    d.ChefProfile.KitchenName,
                    d.ChefProfile.Area,
                    d.ChefProfile.Address,
                    d.Price,
                    d.OriginalPrice,
                    d.ImageUrl,
                    Rating = d.ChefProfile.Reviews.Where(r => r.ModerationStatus == "Approved").Average(r => (double?)r.Rating) ?? 0.0,
                    ReviewCount = d.ChefProfile.Reviews.Count(r => r.ModerationStatus == "Approved")
                })
                .OrderByDescending(d => d.OriginalPrice != null && d.OriginalPrice > d.Price)
                .ThenByDescending(d => d.Rating)
                .ThenByDescending(d => d.Id)
                .Take(6)
                .ToListAsync();

            ViewBag.CarouselDishes = rawCarouselDishes.Select(d => new HomeCarouselDishItem(
                d.Id,
                d.Name,
                d.KitchenName,
                !string.IsNullOrWhiteSpace(d.Area) ? PickupAreas.NameOf(d.Area) : (d.Address ?? "Cairo"),
                d.Price,
                d.OriginalPrice.HasValue && d.OriginalPrice > d.Price ? d.OriginalPrice : null,
                Math.Round(d.Rating, 1),
                d.ReviewCount,
                !string.IsNullOrWhiteSpace(d.ImageUrl)
                    ? d.ImageUrl
                    : "https://images.unsplash.com/photo-1541832676-9b763b0239ab?w=800&auto=format&fit=crop&q=80"
            )).ToList();

            // D19c: Featured chefs = highest rated, using public chef catalog visibility rule
            var rawChefs = await context.ChefProfiles
                .AsNoTracking()
                .Where(c => c.Status == "Approved" && c.User.Status == UserStatus.Active)
                .Select(c => new
                {
                    c.Id,
                    c.KitchenName,
                    ChefName = (c.User.FirstName + " " + c.User.LastName).Trim(),
                    c.Bio,
                    c.PhotoUrl,
                    c.Area,
                    c.Address,
                    c.IsAcceptingOrders,
                    Rating = c.Reviews.Where(r => r.ModerationStatus == "Approved").Average(r => (double?)r.Rating) ?? 0.0,
                    ReviewCount = c.Reviews.Count(r => r.ModerationStatus == "Approved"),
                    WorkingHours = c.WorkingHours.OrderBy(w => w.DayOfWeek).ToList()
                })
                .OrderByDescending(c => c.Rating)
                .ThenByDescending(c => c.ReviewCount)
                .ThenBy(c => c.KitchenName)
                .Take(3)
                .ToListAsync();

            ViewBag.FeaturedChefs = rawChefs.Select(c => new HomeFeaturedChefItem(
                c.Id,
                c.KitchenName,
                !string.IsNullOrWhiteSpace(c.ChefName) ? c.ChefName : c.KitchenName,
                c.Bio,
                c.PhotoUrl,
                !string.IsNullOrWhiteSpace(c.Area) ? PickupAreas.NameOf(c.Area) : (c.Address ?? "Cairo, Egypt"),
                ChefRepository.FormatWorkingHoursSummary(c.WorkingHours),
                c.IsAcceptingOrders,
                Math.Round(c.Rating, 1),
                c.ReviewCount)).ToList();

            // D19d & D18a: Home page reviews = highest rating, most recent first, published (Approved) reviews only
            var topReviews = await context.Reviews
                .AsNoTracking()
                .Where(r => r.ModerationStatus == "Approved"
                            && r.ChefProfile.Status == "Approved"
                            && r.ChefProfile.User.Status == UserStatus.Active)
                .OrderByDescending(r => r.Rating)
                .ThenByDescending(r => r.CreatedAt)
                .Take(3)
                .Select(r => new HomeCustomerReviewItem(
                    r.User != null ? (r.User.FirstName + " " + r.User.LastName).Trim() : "Verified Customer",
                    r.ChefProfile != null ? r.ChefProfile.KitchenName : "Home Kitchen",
                    r.ChefProfileId,
                    r.Rating,
                    r.Comment))
                .ToListAsync();

            ViewBag.CustomerReviews = topReviews;
        }
        catch
        {
            // Keep default carousel fallback IDs if database is unavailable
        }

        return View();
    }

    [HttpGet("/Policies")]
    [HttpGet("/Home/Policies")]
    public async Task<IActionResult> Policies(string? audience = null)
    {
        var settings = await context.PlatformSettings
            .AsNoTracking()
            .OrderByDescending(s => s.Id)
            .FirstOrDefaultAsync();

        var isAdmin = User.Identity?.IsAuthenticated == true && User.IsInRole(AppRoles.Admin);
        var isChef = User.Identity?.IsAuthenticated == true && User.IsInRole(AppRoles.Chef);

        string resolvedAudience;
        if (isAdmin)
        {
            var requested = audience?.Trim().ToLowerInvariant();
            resolvedAudience = requested is "customer" or "chef" or "admin" ? requested : "admin";
        }
        else if (isChef)
        {
            resolvedAudience = "chef";
        }
        else
        {
            resolvedAudience = "customer";
        }

        var vm = new ViewModels.PlatformPoliciesVM
        {
            CommissionRatePercent = Math.Round((settings?.CommissionRate ?? 0.1500m) * 100m, 2),
            RefundWindowHours = settings?.RefundWindowHours ?? 24,
            PointsCapPercent = settings?.PointsCapPercent ?? 50,
            EgpPerPointEarned = settings?.EgpPerPointEarned ?? 10,
            EgpValuePerPoint = settings?.EgpValuePerPoint ?? 0.20m,
            LastUpdatedUtc = settings?.UpdatedAt ?? DateTime.UtcNow,
            ActiveAudience = resolvedAudience
        };

        return View(vm);
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
