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
            availableModels = model.AvailableModels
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

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> NewChat(CancellationToken cancellationToken)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Unauthorized();

        var conversationId = await aiAssistantService.StartNewConversationAsync(user, cancellationToken);
        return Json(new { success = true, conversationId });
    }
}
