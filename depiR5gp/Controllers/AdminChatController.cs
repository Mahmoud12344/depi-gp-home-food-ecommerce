using depiR5gp.Models.Users;
using depiR5gp.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using depiR5gp.ViewModels.Chat;

namespace depiR5gp.Controllers;

[Authorize(Roles = AppRoles.Admin)]
public class AdminChatController(IChatService chatService, ILogger<AdminChatController> logger) : Controller
{
    [HttpGet("Admin/Chats")]
    public async Task<IActionResult> Index([FromQuery] AdminConversationFilter filter, int page = 1)
    {
        return View(await chatService.GetAdminConversationsAsync(filter, page));
    }

    [HttpGet("Admin/Chats/{id:int}")]
    public async Task<IActionResult> Thread(int id)
    {
        var thread = await chatService.GetThreadForAdminAsync(id);
        if (thread is null) return NotFound();

        // Private conversations: keep an audit trail of every admin access.
        logger.LogInformation("Admin {AdminId} viewed chat conversation {ConversationId}",
            User.FindFirstValue(ClaimTypes.NameIdentifier), id);

        return View(thread);
    }
}