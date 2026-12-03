using System.Text.Json;
using depiR5gp.Models.Users;
using depiR5gp.Services.Interfaces;
using depiR5gp.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace depiR5gp.Controllers;

public class AIAssistantController(
    IAiAssistantService aiAssistantService,
    UserManager<AppUser> userManager) : Controller
{
    private static readonly JsonSerializerOptions SseJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(User);
        var model = await aiAssistantService.GetPageModelAsync(user, cancellationToken);
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> History(CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(User);
        var model = await aiAssistantService.GetPageModelAsync(user, cancellationToken);
        return Json(new
        {
            conversationId = model.ConversationId,
            remainingQuota = model.RemainingQuota,
            messages = model.Messages,
            featuredDishes = model.FeaturedDishes,
            availableModels = model.AvailableModels,
            recentConversations = model.RecentConversations
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("AiAssistantPolicy")]
    public async Task<IActionResult> Ask([FromBody] AiAskRequestVM request, CancellationToken cancellationToken)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Prompt))
        {
            return BadRequest(new AiAskResponseVM
            {
                Success = false,
                ErrorMessage = "Please type a question or craving first."
            });
        }

        var user = await userManager.GetUserAsync(User);
        var result = await aiAssistantService.AskAsync(user, request, cancellationToken);

        if (!result.Success)
        {
            return BadRequest(result);
        }

        return Json(result);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("AiAssistantPolicy")]
    public async Task AskStream([FromBody] AiAskRequestVM? request, CancellationToken cancellationToken)
    {
        Response.Headers.ContentType = "text/event-stream; charset=utf-8";
        Response.Headers.CacheControl = "no-cache";
        Response.Headers["X-Accel-Buffering"] = "no";

        async Task WriteSseAsync(object payload)
        {
            var json = JsonSerializer.Serialize(payload, SseJsonOptions);
            await Response.WriteAsync($"data: {json}\n\n", cancellationToken);
            await Response.Body.FlushAsync(cancellationToken);
        }

        if (request is null || string.IsNullOrWhiteSpace(request.Prompt))
        {
            await WriteSseAsync(new { type = "error", errorMessage = "Please type a question or craving first." });
            return;
        }

        var user = await userManager.GetUserAsync(User);
        var result = await aiAssistantService.AskStreamAsync(
            user,
            request,
            async ev =>
            {
                if (ev.Type == "done" && ev.DonePayload is not null)
                {
                    await WriteSseAsync(new { type = "done", payload = ev.DonePayload });
                }
                else
                {
                    await WriteSseAsync(new { type = ev.Type, text = ev.Text });
                }
            },
            cancellationToken);

        if (!result.Success)
        {
            await WriteSseAsync(new
            {
                type = "error",
                errorMessage = result.ErrorMessage ?? "Could not reach the AI Assistant right now.",
                remainingQuota = result.RemainingQuota
            });
        }
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> NewChat(CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Unauthorized();

        var conversationId = await aiAssistantService.StartNewConversationAsync(user, cancellationToken);
        var recentConversations = await aiAssistantService.GetRecentConversationsAsync(user, cancellationToken);
        return Json(new { success = true, conversationId, recentConversations });
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Conversation(int id, CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Unauthorized();

        var messages = await aiAssistantService.GetConversationMessagesAsync(user, id, cancellationToken);
        if (messages is null) return NotFound();

        return Json(new { success = true, conversationId = id, messages });
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConversation(int id, CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Unauthorized();

        var deleted = await aiAssistantService.DeleteConversationAsync(user, id, cancellationToken);
        var recentConversations = await aiAssistantService.GetRecentConversationsAsync(user, cancellationToken);
        return Json(new { success = deleted, recentConversations });
    }
}
