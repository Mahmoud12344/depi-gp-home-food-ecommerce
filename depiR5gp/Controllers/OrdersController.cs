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

        var (isAuthorizedOrPaid, isCaptured, paymentIntentId, verifiedSessionId) =
            await stripePaymentService.VerifyCheckoutSessionStatusAsync(candidateSessionId, order.Id);

        if (!isAuthorizedOrPaid || string.IsNullOrWhiteSpace(verifiedSessionId))
        {
            return;
        }

        string stripeRef = paymentIntentId ?? verifiedSessionId;
        if (isCaptured)
        {
            order.AppendPaymentEvent("Paid", userId, $"Stripe session {verifiedSessionId}");
            order.AppendStatusEvent("Pending", userId, "Card payment confirmed via Stripe Checkout");

            if (order.Payment is not null)
            {
                order.Payment.Status = "Paid";
                order.Payment.StripeReference = stripeRef;
            }
        }
        else
        {
            order.AppendPaymentEvent("Authorized", userId, $"Card hold authorized (Stripe session {verifiedSessionId})");
            order.AppendStatusEvent("Pending", userId, "Order placed with held card payment — awaiting chef acceptance");

            if (order.Payment is not null)
            {
                order.Payment.Status = "Authorized";
                order.Payment.StripeReference = stripeRef;
            }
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

        if (isCaptured)
        {
            await loyaltyPointsService.AwardOrderEarnedPointsAsync(order.Id);
        }

        string pickupSummary = string.IsNullOrWhiteSpace(order.PickupSlot) ? "ASAP" : order.PickupSlot;
        if (order.ChefProfile is not null)
        {
            string chefMsg = isCaptured
                ? $"New paid order #{order.Reference} ({pickupSummary} · {order.Total:0.00} EGP) received!"
                : $"New order #{order.Reference} ({pickupSummary} · {order.Total:0.00} EGP held) awaits your acceptance.";

            await notificationService.NotifyAsync(
                order.ChefProfile.UserId,
                "Order",
                chefMsg,
                "/ChefDashboard/Orders");
        }

        string customerMsg = isCaptured
            ? $"Payment confirmed for order #{order.Reference} ({order.Total:0.00} EGP)!"
            : $"Order #{order.Reference} placed ({pickupSummary})! {order.Total:0.00} EGP is held on your card until {order.ChefProfile?.KitchenName ?? "the kitchen"} accepts.";

        await notificationService.NotifyAsync(
            order.UserId,
            "Order",
            customerMsg,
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

        bool refundQueuedForAdmin = false;
        bool autoReleasedOrRefunded = false;

        if (string.Equals(order.PaymentMethod, "Card", StringComparison.OrdinalIgnoreCase)
            && string.Equals(order.PaymentStatus, "Authorized", StringComparison.OrdinalIgnoreCase))
        {
            var (released, releasedPiId, releaseError) =
                await stripePaymentService.CancelPaymentIntentAsync(order.Payment?.StripeReference ?? string.Empty);

            if (released)
            {
                autoReleasedOrRefunded = true;
                order.AppendPaymentEvent("Released", user.Id, $"Held card authorization released ({releasedPiId})");
                if (order.Payment is not null)
                {
                    order.Payment.Status = "Released";
                }
                context.RefundRequests.Add(new Models.Refunds.RefundRequest
                {
                    OrderId = order.Id,
                    UserId = user.Id,
                    Reason = trimmedReason,
                    Status = "Approved",
                    Decision = "AutoReleased",
                    Amount = order.Total,
                    RequestedAt = DateTime.UtcNow,
                    DecidedAt = DateTime.UtcNow,
                    StripeRefundRef = releasedPiId,
                    ResultLog = $"Stripe hold released automatically ({releasedPiId})"
                });
            }
            else
            {
                refundQueuedForAdmin = true;
                if (!order.RefundRequests.Any(r => r.Status == "Requested" || r.Status == "Approved"))
                {
                    context.RefundRequests.Add(new Models.Refunds.RefundRequest
                    {
                        OrderId = order.Id,
                        UserId = user.Id,
                        Reason = trimmedReason,
                        Status = "Requested",
                        Amount = order.Total,
                        RequestedAt = DateTime.UtcNow,
                        ResultLog = $"Auto-release fallback: {releaseError}"
                    });
                }
                order.AppendPaymentEvent("RefundQueued", user.Id, $"Hold release queued for Admin ({releaseError})");
            }
        }
        else if (string.Equals(order.PaymentMethod, "Card", StringComparison.OrdinalIgnoreCase)
            && string.Equals(order.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase))
        {
            var (refunded, refundId, refundError) =
                await stripePaymentService.CreateRefundAsync(order.Payment?.StripeReference ?? string.Empty, order.Total);

            if (refunded)
            {
                autoReleasedOrRefunded = true;
                order.AppendPaymentEvent("Refunded", user.Id, $"Automatic Stripe refund {refundId} on customer cancellation");
                if (order.Payment is not null)
                {
                    order.Payment.Status = "Refunded";
                }
                context.RefundRequests.Add(new Models.Refunds.RefundRequest
                {
                    OrderId = order.Id,
                    UserId = user.Id,
                    Reason = trimmedReason,
                    Status = "Approved",
                    Decision = "AutoApproved",
                    Amount = order.Total,
                    RequestedAt = DateTime.UtcNow,
                    DecidedAt = DateTime.UtcNow,
                    StripeRefundRef = refundId,
                    ResultLog = $"Automatic Stripe refund succeeded ({refundId})"
                });
            }
            else
            {
                refundQueuedForAdmin = true;
                if (!order.RefundRequests.Any(r => r.Status == "Requested" || r.Status == "Approved"))
                {
                    context.RefundRequests.Add(new Models.Refunds.RefundRequest
                    {
                        OrderId = order.Id,
                        UserId = user.Id,
                        Reason = trimmedReason,
                        Status = "Requested",
                        Amount = order.Total,
                        RequestedAt = DateTime.UtcNow,
                        ResultLog = $"Auto-refund fallback: {refundError}"
                    });
                }
                order.AppendPaymentEvent("RefundQueued", user.Id, $"Automatic refund queued ({refundError})");
            }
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

        if (string.Equals(order.PaymentStatus, "Refunded", StringComparison.OrdinalIgnoreCase))
        {
            await loyaltyPointsService.HandleApprovedCardRefundAsync(order.Id);
        }
        else if (autoReleasedOrRefunded || string.Equals(order.PaymentMethod, "Cash", StringComparison.OrdinalIgnoreCase))
        {
            await loyaltyPointsService.RestoreRedeemedPointsAsync(order.Id);
        }

        if (order.ChefProfile is not null)
        {
            await notificationService.NotifyAsync(
                order.ChefProfile.UserId,
                "Order",
                $"Order #{order.Reference} was cancelled by the customer ({trimmedReason}).",
                "/ChefDashboard/Orders");
        }
        if (refundQueuedForAdmin)
        {
            await notificationService.NotifyAdminsAsync(
                "Refund",
                $"Refund queued for cancelled order #{order.Reference} ({order.Total:0.00} EGP).",
                "/Admin/Refunds");
        }

        TempData["SuccessMessage"] = string.Equals(order.PaymentStatus, "Released", StringComparison.OrdinalIgnoreCase)
            ? $"Order #{order.Reference} cancelled and your held card payment has been released."
            : string.Equals(order.PaymentStatus, "Refunded", StringComparison.OrdinalIgnoreCase)
                ? $"Order #{order.Reference} cancelled and a full refund has been issued to your card."
                : $"Order #{order.Reference} has been cancelled.";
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

