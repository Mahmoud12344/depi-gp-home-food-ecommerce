using System.Security.Claims;
using depiR5gp.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace depiR5gp.Controllers;

[Authorize]
public class NotificationsController(INotificationService notifications) : Controller
{
    private bool TryGetUserId(out int userId)
        => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);

    // GET /Notifications -> full paginated notification history
    [HttpGet]
    public async Task<IActionResult> Index(string filter = "all", int page = 1)
    {
        if (!TryGetUserId(out int userId)) return Challenge();
        var vm = await notifications.GetHistoryAsync(userId, filter, page);
        return View(vm);
    }

    // GET /Notifications/Feed  -> { unread, items: [...] }  (polled by the bell)
    [HttpGet]
    public async Task<IActionResult> Feed()
    {
        if (!TryGetUserId(out int userId)) return Unauthorized();
        return Json(await notifications.GetFeedAsync(userId));
    }

    // GET /Notifications/Open/5 -> marks as read, then redirects to the notification's link
    [HttpGet]
    public async Task<IActionResult> Open(int id)
    {
        if (!TryGetUserId(out int userId)) return Challenge();

        var link = await notifications.OpenAsync(userId, id);
        if (link is null) return NotFound();

        // only ever redirect inside the site
        return !string.IsNullOrWhiteSpace(link) && Url.IsLocalUrl(link)
            ? LocalRedirect(link)
            : RedirectToAction(nameof(Index));
    }

    // POST /Notifications/Dismiss/5 -> marks a single notification as seen without navigating away
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Dismiss(int id)
    {
        if (!TryGetUserId(out int userId)) return Unauthorized();
        await notifications.MarkReadAsync(userId, id);
        return NoContent();
    }

    // POST /Notifications/MarkAllRead (CSRF token sent in the RequestVerificationToken header)
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllRead()
    {
        if (!TryGetUserId(out int userId)) return Unauthorized();
        await notifications.MarkAllReadAsync(userId);
        return NoContent();
    }

    // POST /Notifications/MarkAllReadPage -> marks all seen and redirects back to history
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllReadPage(string filter = "all")
    {
        if (!TryGetUserId(out int userId)) return Challenge();
        await notifications.MarkAllReadAsync(userId);
        TempData["SuccessMessage"] = "All notifications marked as seen.";
        return RedirectToAction(nameof(Index), new { filter });
    }

    // POST /Notifications/ClearRead -> permanently removes seen notifications from history
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ClearRead(string filter = "all")
    {
        if (!TryGetUserId(out int userId)) return Challenge();
        int removed = await notifications.ClearReadAsync(userId);
        if (removed > 0)
        {
            TempData["SuccessMessage"] = $"Removed {removed} seen notification{(removed == 1 ? "" : "s")}.";
        }
        return RedirectToAction(nameof(Index), new { filter });
    }
}