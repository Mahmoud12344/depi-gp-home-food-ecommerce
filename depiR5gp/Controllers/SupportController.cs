using System.Security.Claims;
using depiR5gp.Data;
using depiR5gp.Models.Support;
using depiR5gp.Models.Users;
using depiR5gp.Services.Interfaces;
using depiR5gp.ViewModels;
using depiR5gp.ViewModels.Support;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace depiR5gp.Controllers;

[Authorize]
public class SupportController(ISupportService support, ApplicationDbContext context) : Controller
{
    private const string CaseUsers = $"{AppRoles.Customer},{AppRoles.Chef}";

    private bool TryGetUserId(out int userId)
        => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);

    private string CurrentRole => User.IsInRole(AppRoles.Chef) ? AppRoles.Chef : AppRoles.Customer;

    // Chef pages render inside the chef portal layout and need its header data
    private async Task LoadChefHeaderAsync(int userId)
    {
        if (!User.IsInRole(AppRoles.Chef)) return;
        var chef = await context.ChefProfiles.FirstOrDefaultAsync(c => c.UserId == userId);
        if (chef is not null)
            ViewData["ChefHeader"] = await ChefPortalHeaderVM.LoadAsync(context, chef);
    }

    [Authorize(Roles = CaseUsers)]
    public async Task<IActionResult> Index(string? status = "all")
    {
        if (!TryGetUserId(out int userId)) return Challenge();
        await LoadChefHeaderAsync(userId);

        ViewBag.CurrentStatus = status ?? "all";
        var items = await support.GetMyCasesAsync(userId, status);
        return View(items);
    }

    [Authorize(Roles = CaseUsers)]
    [HttpGet]
    public async Task<IActionResult> NewCase(int? orderId)
    {
        if (!TryGetUserId(out int userId)) return Challenge();
        await LoadChefHeaderAsync(userId);

        var vm = await support.BuildNewCaseFormAsync(userId, CurrentRole, new CreateSupportCaseVM { OrderId = orderId });
        return View(vm);
    }

    [Authorize(Roles = CaseUsers)]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> NewCase(CreateSupportCaseVM input)
    {
        if (!TryGetUserId(out int userId)) return Challenge();

        if (ModelState.IsValid)
        {
            var (ok, message, caseId) = await support.CreateAsync(userId, CurrentRole, input);
            if (ok)
            {
                TempData["SuccessMessage"] = message;
                return RedirectToAction(nameof(CaseDetails), new { id = caseId });
            }
            ModelState.AddModelError(string.Empty, message);
        }

        await LoadChefHeaderAsync(userId);
        return View(await support.BuildNewCaseFormAsync(userId, CurrentRole, input));
    }

    [Authorize(Roles = CaseUsers)]
    public async Task<IActionResult> CaseDetails(int id)
    {
        if (!TryGetUserId(out int userId)) return Challenge();
        var model = await support.GetMyCaseAsync(userId, id);
        if (model is null) return NotFound();

        await LoadChefHeaderAsync(userId);
        return View(model);
    }

    [Authorize(Roles = CaseUsers)]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Reply(int caseId, string replyText)
    {
        if (!TryGetUserId(out int userId)) return Challenge();
        var (ok, message) = await support.ReplyAsRequesterAsync(userId, caseId, replyText);
        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = message;
        return RedirectToAction(nameof(CaseDetails), new { id = caseId });
    }

    [Authorize(Roles = CaseUsers)]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Reopen(int caseId)
    {
        if (!TryGetUserId(out int userId)) return Challenge();
        var (ok, message) = await support.ReopenAsync(userId, caseId);
        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = message;
        return RedirectToAction(nameof(CaseDetails), new { id = caseId });
    }

    // Existing static prototype - left untouched for now
    [Authorize(Roles = $"{AppRoles.Support},{AppRoles.Admin}")]
    public IActionResult AgentDesk() => View();
}