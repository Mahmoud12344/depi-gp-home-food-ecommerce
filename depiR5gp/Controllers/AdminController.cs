using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using depiR5gp.Models.Payments;
using depiR5gp.Models.Platform;
using depiR5gp.Models.Support;
using depiR5gp.Models.Users;
using depiR5gp.Repositories.Interfaces;
using depiR5gp.Services.Implementations;
using depiR5gp.Services.Interfaces;
using depiR5gp.ViewModels.AdminDashboard;
using System.Threading.Tasks;

namespace depiR5gp.Controllers;

[Authorize(Roles = AppRoles.Admin)]
public class AdminController : Controller
{
    private static readonly string[] ValidReviewStatuses = ["Pending", "Approved", "Rejected"];
    private static readonly string[] ValidApplicationStatuses = ["Pending", "Approved", "Rejected", "Suspended"];
    private static readonly string[] ValidRefundStatuses = ["Requested", "Approved", "Rejected"];
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAdminService _adminService;
    private readonly IAdminDashboardService _dashboardService;
    private readonly IChefService _chefService;
    private readonly INotificationService _notificationService;

    public AdminController(
        IUnitOfWork unitOfWork,
        IAdminService adminService,
        IAdminDashboardService dashboardService,
        IChefService chefService,
        INotificationService notificationService)
    {
        _unitOfWork = unitOfWork;
        _adminService = adminService;
        _dashboardService = dashboardService;
        _chefService = chefService;
        _notificationService = notificationService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? range = "month", CancellationToken cancellationToken = default)
    {
        var model = await _dashboardService.GetDashboardAsync(range, cancellationToken);
        ViewData["PendingChefApplicationsCount"] = model.PendingApplicationsCount;
        ViewBag.CommissionRate = await _chefService.GetCommissionRate();
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Chefs(string? status = "Pending")
    {
        string normalizedStatus = ValidApplicationStatuses.FirstOrDefault(
            s => s.Equals(status, StringComparison.OrdinalIgnoreCase)) ?? "all";

        var allApplications = await _adminService.GetChefApplicationsAsync("all");
        ViewData["PendingChefApplicationsCount"] = allApplications.Count(c => c.Status == "Pending");
        ViewBag.CurrentStatus = normalizedStatus;

        var filtered = normalizedStatus == "all"
            ? allApplications
            : allApplications.Where(c => c.Status == normalizedStatus).ToList();

        return View(filtered);
    }

    [HttpGet]
    public async Task<IActionResult> Orders(CancellationToken cancellationToken = default)
    {
        var dashboard = await _dashboardService.GetDashboardAsync("all", cancellationToken);
        ViewData["PendingChefApplicationsCount"] = dashboard.PendingApplicationsCount;

        var allOrders = await _unitOfWork.Orders.GetValidOrdersWithChefAsync(startDate: null, cancellationToken);

        decimal platformRate = dashboard.EffectiveCommissionRate;
        var rows = allOrders.Select(o =>
        {
            decimal rate = o.CommissionRate > 1m ? o.CommissionRate / 100m : (o.CommissionRate > 0 ? o.CommissionRate : platformRate);
            return new AdminOrderSettlementRowVM
            {
                OrderId = o.Id,
                Reference = o.Reference,
                ChefProfileId = o.ChefProfileId,
                KitchenName = o.ChefProfile?.KitchenName ?? $"Kitchen #{o.ChefProfileId}",
                CustomerName = o.User != null ? $"{o.User.FirstName} {o.User.LastName}".Trim() : $"Customer #{o.UserId}",
                CreatedAt = o.CreatedAt,
                Status = o.Status,
                PaymentMethod = o.PaymentMethod,
                GrossAmount = o.Total,
                CommissionRatePercent = Math.Round(rate * 100m, 2),
                CommissionAmount = o.CommissionAmount
            };
        }).ToList();

        return View(new AdminOrdersSettlementPageVM
        {
            EffectiveCommissionPercent = dashboard.EffectiveCommissionPercent,
            Orders = rows
        });
    }

    [HttpGet]
    public async Task<IActionResult> Payouts(CancellationToken cancellationToken = default)
    {
        var dashboard = await _dashboardService.GetDashboardAsync("all", cancellationToken);
        ViewData["PendingChefApplicationsCount"] = dashboard.PendingApplicationsCount;
        ViewBag.CommissionRate = dashboard.EffectiveCommissionRate;

        var allPayouts = await _unitOfWork.Orders.GetPayoutsWithDetailsAsync(cancellationToken);

        var payoutHistory = allPayouts.Select(p =>
        {
            var (channel, note) = AdminDashboardService.SplitPayoutReference(p.Reference, p.Id);
            var ts = p.LedgerEntries.OrderByDescending(l => l.CreatedAt).Select(l => (DateTime?)l.CreatedAt).FirstOrDefault()
                     ?? DateTime.UtcNow;
            return new AdminPayoutLogRowVM
            {
                PayoutId = p.Id,
                ChefProfileId = p.ChefProfileId,
                KitchenName = p.ChefProfile?.KitchenName ?? $"Kitchen #{p.ChefProfileId}",
                Amount = p.Amount,
                ChannelLabel = channel,
                ReferenceNote = note,
                Status = p.Status,
                CreatedAt = ts
            };
        }).ToList();

        return View(new AdminPayoutsPageVM
        {
            EffectiveCommissionPercent = dashboard.EffectiveCommissionPercent,
            ChefPayoutOptions = dashboard.ChefPayoutOptions,
            PayoutHistory = payoutHistory
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApprovePayout(int payoutId)
    {
        var (success, message) = await _adminService.ApprovePayoutAsync(payoutId);
        TempData[success ? "SuccessMessage" : "ErrorMessage"] = message;
        return RedirectToAction(nameof(Payouts));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectPayout(int payoutId, string? rejectionReason)
    {
        var (success, message) = await _adminService.RejectPayoutAsync(payoutId, rejectionReason);
        TempData[success ? "SuccessMessage" : "ErrorMessage"] = message;
        return RedirectToAction(nameof(Payouts));
    }

    [HttpGet]
    public async Task<IActionResult> Settings(string? faqSearch = null)
    {
        var settingsList = await _unitOfWork.PlatformSettingRepository.GetAllAsync();
        var settings = settingsList.FirstOrDefault() ?? new PlatformSettings();

        IEnumerable<Faq> faqs = string.IsNullOrWhiteSpace(faqSearch)
            ? await _unitOfWork.Faqs.GetAllAsync()
            : await _unitOfWork.Faqs.FindAsync(f =>
                f.Question.Contains(faqSearch.Trim()) || f.Answer.Contains(faqSearch.Trim()));

        ViewBag.Faqs = faqs.OrderByDescending(f => f.UpdatedAt).ThenByDescending(f => f.Id).ToList();
        ViewBag.FaqSearch = faqSearch;
        return View(settings);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Settings(
        string? actionType,
        decimal? commissionRate,
        int? pointsCapPercent,
        int? egpPerPointEarned,
        decimal? egpValuePerPoint,
        string? question,
        string? category,
        string? answer,
        int? faqId)
    {
        int? adminUserId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int uid) ? uid : null;

        if (string.Equals(actionType, "AddFaq", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(question) || string.IsNullOrWhiteSpace(answer))
            {
                TempData["ErrorMessage"] = "Both question and verified answer are required to add an FAQ entry.";
                return RedirectToAction(nameof(Settings));
            }

            string cleanCategory = string.IsNullOrWhiteSpace(category) ? "General" : category.Trim();
            string storedQuestion = $"[{cleanCategory}] {question.Trim()}";

            await _unitOfWork.Faqs.AddAsync(new Faq
            {
                Question = storedQuestion.Length > 300 ? storedQuestion[..300] : storedQuestion,
                Answer = answer.Trim(),
                UpdatedByUserId = adminUserId,
                UpdatedAt = DateTime.UtcNow
            });
            await _unitOfWork.SaveChangesAsync();

            TempData["SuccessMessage"] = "FAQ entry added to AI knowledge base.";
            return RedirectToAction(nameof(Settings));
        }

        if (string.Equals(actionType, "DeleteFaq", StringComparison.OrdinalIgnoreCase))
        {
            if (faqId.HasValue)
            {
                var faq = await _unitOfWork.Faqs.GetByIdAsync(faqId.Value);
                if (faq is not null)
                {
                    _unitOfWork.Faqs.Remove(faq);
                    await _unitOfWork.SaveChangesAsync();
                    TempData["SuccessMessage"] = "FAQ entry removed.";
                    return RedirectToAction(nameof(Settings));
                }
            }

            TempData["ErrorMessage"] = "FAQ entry not found.";
            return RedirectToAction(nameof(Settings));
        }

        if (commissionRate is null or < 5 or > 35)
        {
            TempData["ErrorMessage"] = "Commission rate must be between 5% and 35%.";
            return RedirectToAction(nameof(Settings));
        }

        int capPct = pointsCapPercent ?? 50;
        int egpPerPt = egpPerPointEarned ?? 10;
        decimal valPerPt = egpValuePerPoint ?? 0.20m;

        if (capPct is < 0 or > 100 || egpPerPt <= 0 || valPerPt <= 0m)
        {
            TempData["ErrorMessage"] = "Loyalty parameters must be positive (cap 0-100%, EGP per point > 0, point value > 0).";
            return RedirectToAction(nameof(Settings));
        }

        decimal decimalRate = Math.Round(commissionRate.Value / 100m, 4);
        var settingsList = await _unitOfWork.PlatformSettingRepository.GetAllAsync();
        var settings = settingsList.FirstOrDefault();

        if (settings is null)
        {
            settings = new PlatformSettings
            {
                CommissionRate = decimalRate,
                PointsCapPercent = capPct,
                EgpPerPointEarned = egpPerPt,
                EgpValuePerPoint = Math.Round(valPerPt, 4),
                UpdatedByUserId = adminUserId,
                UpdatedAt = DateTime.UtcNow
            };
            await _unitOfWork.PlatformSettingRepository.AddAsync(settings);
        }
        else
        {
            settings.CommissionRate = decimalRate;
            settings.PointsCapPercent = capPct;
            settings.EgpPerPointEarned = egpPerPt;
            settings.EgpValuePerPoint = Math.Round(valPerPt, 4);
            settings.UpdatedByUserId = adminUserId;
            settings.UpdatedAt = DateTime.UtcNow;
            _unitOfWork.PlatformSettingRepository.Update(settings);
        }

        await _unitOfWork.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Platform settings updated (Commission: {commissionRate.Value:0.##}%, Loyalty Cap: {capPct}%, 1 pt/{egpPerPt} EGP, {valPerPt:0.##} EGP/pt).";
        return RedirectToAction(nameof(Settings));
    }

    [HttpGet]
    public async Task<IActionResult> Reviews(string? status = "all")
    {
        string normalizedStatus = ValidReviewStatuses.FirstOrDefault(
            s => s.Equals(status, StringComparison.OrdinalIgnoreCase)) ?? "all";

        var reviews = await _unitOfWork.Reviews.GetForModerationAsync(normalizedStatus);
        ViewBag.CurrentStatus = normalizedStatus;

        return View(reviews);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reviews(int reviewId, string moderationAction, string? status = "all")
    {
        var review = await _unitOfWork.Reviews.GetByIdAsync(reviewId);
        if (review is not null)
        {
            switch (moderationAction)
            {
                case "Approve":
                    review.ModerationStatus = "Approved";
                    await _unitOfWork.SaveChangesAsync();
                    await _notificationService.NotifyAsync(
                        review.UserId,
                        "Review",
                        "Your review has been approved and is now visible on the kitchen profile.",
                        $"/Orders/Track/{review.OrderId}");
                    break;
                case "Reject":
                    review.ModerationStatus = "Rejected";
                    await _unitOfWork.SaveChangesAsync();
                    await _notificationService.NotifyAsync(
                        review.UserId,
                        "Review",
                        "Your review was not approved by moderation.",
                        $"/Orders/Track/{review.OrderId}");
                    break;
                case "Delete":
                    _unitOfWork.Reviews.Remove(review);
                    await _unitOfWork.SaveChangesAsync();
                    break;
            }
        }

        string redirectStatus = ValidReviewStatuses.FirstOrDefault(
            s => s.Equals(status, StringComparison.OrdinalIgnoreCase)) ?? "all";

        return RedirectToAction(nameof(Reviews), new { status = redirectStatus });
    }

    [HttpGet]
    public async Task<IActionResult> ReviewApplication(int id)
    {
        var chefProfile = await _adminService.GetChefApplicationAsync(id);
        if (chefProfile == null) return NotFound("Chef application not found.");
        return View(chefProfile);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveApplication(int id, string? approvalNotes)
    {
        var success = await _adminService.ApproveApplicationAsync(id, approvalNotes);
        if (!success)
        {
            TempData["ErrorMessage"] = "This application was not found or has already been processed.";
            return RedirectToAction(nameof(Chefs));
        }

        TempData["SuccessMessage"] = "Chef application has been approved successfully.";
        return RedirectToAction(nameof(Chefs));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectApplication(int id, string rejectionReason)
    {
        if (string.IsNullOrWhiteSpace(rejectionReason))
        {
            TempData["ErrorMessage"] = "A rejection reason is required.";
            return RedirectToAction(nameof(ReviewApplication), new { id });
        }

        var success = await _adminService.RejectApplicationAsync(id, rejectionReason);
        if (!success)
        {
            TempData["ErrorMessage"] = "This application was not found or has already been processed.";
            return RedirectToAction(nameof(Chefs));
        }

        TempData["SuccessMessage"] = "Chef application has been rejected.";
        return RedirectToAction(nameof(Chefs));
    }

    [HttpGet]
    public async Task<IActionResult> Refunds(string? status = "Requested")
    {
        string normalizedStatus = ValidRefundStatuses.FirstOrDefault(
            s => s.Equals(status, StringComparison.OrdinalIgnoreCase)) ?? "all";

        var items = await _adminService.GetRefundRequestsAsync(normalizedStatus);

        ViewBag.CurrentStatus = normalizedStatus;
        return View(items);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveRefund(int id)
    {
        int? adminUserId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int uid) ? uid : null;
        var (success, message) = await _adminService.ApproveRefundAsync(id, adminUserId);
        TempData[success ? "SuccessMessage" : "ErrorMessage"] = message;
        return RedirectToAction(nameof(Refunds));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectRefund(int id, string? rejectionReason)
    {
        int? adminUserId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int uid) ? uid : null;
        var (success, message) = await _adminService.RejectRefundAsync(id, adminUserId, rejectionReason);
        TempData[success ? "SuccessMessage" : "ErrorMessage"] = message;
        return RedirectToAction(nameof(Refunds));
    }
}
