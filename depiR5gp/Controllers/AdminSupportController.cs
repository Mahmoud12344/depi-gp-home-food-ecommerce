using System.Security.Claims;
using depiR5gp.Models.Users;
using depiR5gp.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace depiR5gp.Controllers;

[Authorize(Roles = $"{AppRoles.Admin},{AppRoles.Support}")]
[Route("Admin/Support")]
public class AdminSupportController(ISupportService support) : Controller
{
    private int AdminId => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int id) ? id : 0;

    [HttpGet("")]
    public async Task<IActionResult> Index(string? status = "active", string? role = null, string? search = null)
        => View(await support.GetQueueAsync(status, role, search));

    [HttpGet("Details/{id:int}")]
    public async Task<IActionResult> Details(int id)
    {
        var model = await support.GetAdminCaseAsync(id, AdminId);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost("Take/{id:int}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Take(int id)
    {
        var (ok, message) = await support.TakeAsync(AdminId, id);
        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = message;
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("Reply/{id:int}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Reply(int id, string text, bool internalNote = false, bool requestInfo = false)
    {
        var (ok, message) = await support.AdminReplyAsync(AdminId, id, text, internalNote, requestInfo);
        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = message;
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("Decide/{id:int}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Decide(int id, string decision, string? note)
    {
        var (ok, message) = await support.DecideAsync(AdminId, id, decision, note);
        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = message;
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost("Close/{id:int}"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Close(int id)
    {
        var (ok, message) = await support.CloseAsync(AdminId, id);
        TempData[ok ? "SuccessMessage" : "ErrorMessage"] = message;
        return RedirectToAction(nameof(Details), new { id });
    }
}