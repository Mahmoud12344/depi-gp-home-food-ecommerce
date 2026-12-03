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
            : Redirect("/");
    }

    // POST /Notifications/MarkAllRead (CSRF token sent in the RequestVerificationToken header)
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllRead()
    {
        if (!TryGetUserId(out int userId)) return Unauthorized();
        await notifications.MarkAllReadAsync(userId);
        return NoContent();
    }
}