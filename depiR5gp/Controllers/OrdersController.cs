using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using depiR5gp.Data;
using depiR5gp.Models.Orders;
using depiR5gp.Models.Users;
using depiR5gp.Repositories.Interfaces;
using depiR5gp.Services.Interfaces;
using depiR5gp.ViewModels;

namespace depiR5gp.Controllers;

[Authorize]
public class OrdersController(
    ApplicationDbContext context,
    UserManager<AppUser> userManager,
    IStripePaymentService stripePaymentService,
    IUserManagementService userManagementService,
    ILoyaltyPointsService loyaltyPointsService,
    INotificationService notificationService) : Controller
{
    public async Task<IActionResult> Confirmation(int id, string? session_id = null)
    {
        AppUser? user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();

        Order? order = await context.Orders
            .Include(item => item.ChefProfile)
            .Include(item => item.Payment)
            .Include(item => item.Items)
            .SingleOrDefaultAsync(item => item.Id == id && item.UserId == user.Id);

        if (order is null) return NotFound();

        await TrySyncStripePaymentAsync(order, user.Id, session_id);
        return View(new OrderTrackingVM { Order = order });
    }

    public async Task<IActionResult> Track(int id)
    {
        AppUser? user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        Order? order = await context.Orders
            .Include(item => item.ChefProfile)
            .Include(item => item.Payment)
            .Include(item => item.Review)
            .Include(item => item.RefundRequests)
            .Include(item => item.Items)
            .ThenInclude(item => item.Options)
            .SingleOrDefaultAsync(item => item.Id == id && item.UserId == user.Id);

        if (order is null) return NotFound();

        await TrySyncStripePaymentAsync(order, user.Id, null);
        return View(new OrderTrackingVM { Order = order });
    }

    private async Task TrySyncStripePaymentAsync(Order order, int userId, string? sessionId)
    {
        if (!string.Equals(order.Status, "PendingPayment", StringComparison.OrdinalIgnoreCase)
            || !string.Equals(order.PaymentMethod, "Card", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        string? candidateSessionId = !string.IsNullOrWhiteSpace(sessionId)
            ? sessionId.Trim()
            : (order.Payment?.StripeReference is { } sr && sr.StartsWith("cs_", StringComparison.OrdinalIgnoreCase) ? sr : null);

        if (string.IsNullOrWhiteSpace(candidateSessionId))
        {
            return;
        }

        var (isPaid, paymentIntentId, verifiedSessionId) =
            await stripePaymentService.VerifyCheckoutSessionPaidAsync(candidateSessionId, order.Id);

        if (!isPaid || string.IsNullOrWhiteSpace(verifiedSessionId))
        {
            return;
        }

        order.AppendPaymentEvent("Paid", userId, $"Stripe session {verifiedSessionId}");
        order.AppendStatusEvent("Pending", userId, "Card payment confirmed via Stripe Checkout");

        if (order.Payment is not null)
        {
            order.Payment.Status = "Paid";
            order.Payment.StripeReference = paymentIntentId ?? verifiedSessionId;
        }

        var carts = await context.Carts
            .Include(c => c.Items)
            .Where(c => c.UserId == order.UserId && c.ChefProfileId == order.ChefProfileId)
            .ToListAsync();

        foreach (var cart in carts)
        {
            context.CartItems.RemoveRange(cart.Items);
            context.Carts.Remove(cart);
        }

        await context.SaveChangesAsync();
        await loyaltyPointsService.AwardOrderEarnedPointsAsync(order.Id);

        if (order.ChefProfile is not null)
        {
            await notificationService.NotifyAsync(
                order.ChefProfile.UserId,
                "Order",
                $"New paid order #{order.Reference} ({order.Total:0.00} EGP) received!",
                "/ChefDashboard/Orders");
        }
        await notificationService.NotifyAsync(
            order.UserId,
            "Order",
            $"Payment confirmed for order #{order.Reference} ({order.Total:0.00} EGP)!",
            $"/Orders/Track/{order.Id}");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int orderId, string cancelReason, string? cancelNotes)
    {
        AppUser? user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();

        Order? order = await context.Orders
            .Include(o => o.ChefProfile)
            .Include(o => o.Payment)
            .Include(o => o.RefundRequests)
            .SingleOrDefaultAsync(o => o.Id == orderId && o.UserId == user.Id);

        if (order is null) return NotFound();

        if (!string.Equals(order.Status, "Pending", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(order.Status, "Accepted", StringComparison.OrdinalIgnoreCase))
        {
            TempData["ErrorMessage"] = "Orders can only be cancelled before kitchen preparation starts.";
            return RedirectToAction(nameof(Track), new { id = orderId });
        }

        string reasonLabel = cancelReason switch
        {
            "changed_mind" => "Changed mind",
            "wrong_pickup" => "Selected wrong pickup slot or location",
            "ordered_by_mistake" => "Placed order by mistake",
            _ => "Customer cancelled"
        };

        if (!string.IsNullOrWhiteSpace(cancelNotes))
        {
            reasonLabel = $"{reasonLabel}: {cancelNotes.Trim()}";
        }

        string trimmedReason = reasonLabel.Length > 250 ? reasonLabel[..250] : reasonLabel;
        order.CancellationReason = trimmedReason;
        order.AppendStatusEvent("Cancelled", user.Id, trimmedReason);

        if (string.Equals(order.PaymentMethod, "Card", StringComparison.OrdinalIgnoreCase)
            && string.Equals(order.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase))
        {
            if (!order.RefundRequests.Any(r => r.Status == "Requested" || r.Status == "Approved"))
            {
                context.RefundRequests.Add(new Models.Refunds.RefundRequest
                {
                    OrderId = order.Id,
                    UserId = user.Id,
                    Reason = trimmedReason,
                    Status = "Requested",
                    Amount = order.Total,
                    RequestedAt = DateTime.UtcNow
                });
            }
            order.AppendPaymentEvent("RefundQueued", user.Id, "Automatic refund queued on customer cancellation");
        }
        else if (string.Equals(order.PaymentMethod, "Cash", StringComparison.OrdinalIgnoreCase))
        {
            order.AppendPaymentEvent("PaymentVoided", user.Id, "Cash order cancelled before cooking");
            if (order.Payment is not null)
            {
                order.Payment.Status = "Voided";
            }
        }

        await context.SaveChangesAsync();

        if (order.ChefProfile is not null)
        {
            await notificationService.NotifyAsync(
                order.ChefProfile.UserId,
                "Order",
                $"Order #{order.Reference} was cancelled by the customer ({trimmedReason}).",
                "/ChefDashboard/Orders");
        }
        if (string.Equals(order.PaymentMethod, "Card", StringComparison.OrdinalIgnoreCase)
            && string.Equals(order.PaymentStatus, "RefundQueued", StringComparison.OrdinalIgnoreCase))
        {
            await notificationService.NotifyAdminsAsync(
                "Refund",
                $"Refund queued for cancelled order #{order.Reference} ({order.Total:0.00} EGP).",
                "/Admin/Refunds");
        }

        TempData["SuccessMessage"] = $"Order #{order.Reference} has been cancelled.";
        return RedirectToAction(nameof(Track), new { id = orderId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmPickup(int orderId)
    {
        AppUser? user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();

        Order? order = await context.Orders
            .Include(o => o.ChefProfile)
            .Include(o => o.Payment)
            .SingleOrDefaultAsync(o => o.Id == orderId && o.UserId == user.Id);

        if (order is null) return NotFound();

        if (!string.Equals(order.Status, "Ready", StringComparison.OrdinalIgnoreCase))
        {
            TempData["ErrorMessage"] = "Pickup can only be confirmed once the kitchen marks your order Ready.";
            return RedirectToAction(nameof(Track), new { id = orderId });
        }

        order.AppendStatusEvent("Completed", user.Id, "Customer confirmed pickup");
        if (string.Equals(order.PaymentMethod, "Cash", StringComparison.OrdinalIgnoreCase) && order.PaymentStatus != "Paid")
        {
            order.AppendPaymentEvent("Paid", user.Id, "Cash collected at pickup counter");
            if (order.Payment is not null)
            {
                order.Payment.Status = "Paid";
            }
        }

        await context.SaveChangesAsync();
        if (order.ChefProfile is not null)
        {
            await notificationService.NotifyAsync(
                order.ChefProfile.UserId,
                "Order",
                $"Customer confirmed pickup for order #{order.Reference}.",
                "/ChefDashboard/Orders");
        }
        if (string.Equals(order.PaymentMethod, "Cash", StringComparison.OrdinalIgnoreCase))
        {
            await loyaltyPointsService.AwardOrderEarnedPointsAsync(order.Id);
        }
        await userManagementService.CompleteDeferredChefSuspensionIfReadyAsync(order.ChefProfileId);
        TempData["SuccessMessage"] = $"Order #{order.Reference} marked as Completed. Enjoy your meal!";
        return RedirectToAction(nameof(Track), new { id = orderId });
    }
}

