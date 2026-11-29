using System.Security.Claims;
using depiR5gp.Data;
using depiR5gp.Models.Users;
using depiR5gp.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using depiR5gp.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace depiR5gp.Controllers;

[Authorize]
public class ChatController(IChatService chatService, ApplicationDbContext context) : Controller
{
    // 3 files x 8 MB + form overhead
    private const long MaxUploadRequestBytes = 26 * 1024 * 1024;

    public async Task<IActionResult> Index(int? id)
    {
        if (!TryGetUserId(out int userId)) return Challenge();

        var model = await chatService.GetInboxAsync(userId, id);
        if (id.HasValue && model.SelectedThread is null) return NotFound();

        if (User.IsInRole(AppRoles.Chef))
        {
            var chef = await context.ChefProfiles.FirstOrDefaultAsync(c => c.UserId == userId);
            if (chef is not null)
                ViewData["ChefHeader"] = await ChefPortalHeaderVM.LoadAsync(context, chef);
        }

        return View("Index", model);
    }

    // Keeps the old /Chat/Conversation?id= links working
    public IActionResult Conversation(int id) => RedirectToAction(nameof(Index), new { id });

    // Entry point for "Chat with Chef" buttons: POST /Chat/Start  (chefId = ChefProfile.Id)
    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = AppRoles.Customer)]
    public async Task<IActionResult> Start(int chefId)
    {
        if (!TryGetUserId(out int userId)) return Challenge();

        try
        {
            int conversationId = await chatService.StartConversationAsync(userId, chefId);
            return RedirectToAction(nameof(Index), new { id = conversationId });
        }
        catch (ChatException ex)
        {
            TempData["ErrorMessage"] = ex.Message;
            return RedirectToAction(nameof(Index));
        }
    }

    [HttpGet]
    public async Task<IActionResult> Messages(int conversationId, int? beforeId)
    {
        if (!TryGetUserId(out int userId)) return Unauthorized();

        try
        {
            var messages = await chatService.GetMessagesAsync(
                conversationId, userId, User.IsInRole(AppRoles.Admin), beforeId);
            return Json(messages);
        }
        catch (ChatException)
        {
            return NotFound();
        }
    }

    // Hub methods can't receive files, so uploads go over HTTP; the service then broadcasts via SignalR.
    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(MaxUploadRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadRequestBytes)]
    public async Task<IActionResult> Upload(int conversationId, string? text, List<IFormFile> files)
    {
        if (!TryGetUserId(out int userId)) return Unauthorized();

        var streams = new List<Stream>();
        try
        {
            var uploads = new List<ChatAttachmentUpload>();
            foreach (var file in files)
            {
                var stream = file.OpenReadStream();
                streams.Add(stream);
                uploads.Add(new ChatAttachmentUpload(stream, file.FileName, file.Length));
            }

            var message = await chatService.SendMessageAsync(userId, conversationId, text, uploads);
            return Json(message);
        }
        catch (ChatException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        finally
        {
            foreach (var stream in streams) await stream.DisposeAsync();
        }
    }

    // Authorized download: only the two participants (or an admin) can open a chat file.
    public async Task<IActionResult> Attachment(int id)
    {
        if (!TryGetUserId(out int userId)) return Unauthorized();

        var file = await chatService.GetAttachmentAsync(id, userId, User.IsInRole(AppRoles.Admin));
        if (file is null) return NotFound();

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers.CacheControl = "private, max-age=3600";

        // Images render inline; everything else is forced to download.
        return file.IsImage
            ? File(file.Content, file.ContentType)
            : File(file.Content, file.ContentType, file.FileName);
    }

    private bool TryGetUserId(out int userId) =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId) && userId > 0;
}