using depiR5gp.Data;
using depiR5gp.Models.Orders;
using depiR5gp.Options;
using depiR5gp.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Stripe;
using Stripe.Checkout;

namespace depiR5gp.Controllers;

[ApiController]
[Route("stripe/webhook")]
[IgnoreAntiforgeryToken]
public class StripeWebhookController(
    ApplicationDbContext context,
    IOptions<StripeOptions> stripeOptions,
    IStripePaymentService stripePaymentService,
    ILoyaltyPointsService loyaltyPointsService,
    INotificationService notificationService,
    ILogger<StripeWebhookController> logger) : ControllerBase
{
    private readonly StripeOptions _stripeOptions = stripeOptions.Value;

    [HttpPost]
    public async Task<IActionResult> Handle(CancellationToken cancellationToken)
    {
        string json;
        using (var reader = new StreamReader(Request.Body))
        {
            json = await reader.ReadToEndAsync(cancellationToken);
        }

        string? signature = Request.Headers["Stripe-Signature"];
        if (string.IsNullOrWhiteSpace(signature) || string.IsNullOrWhiteSpace(_stripeOptions.WebhookSecret))
        {
            return BadRequest();
        }

        Event stripeEvent;
        try
        {
            stripeEvent = EventUtility.ConstructEvent(json, signature, _stripeOptions.WebhookSecret);
        }
        catch (StripeException ex)
        {
            logger.LogWarning(ex, "Stripe webhook signature verification failed.");
            return BadRequest();
        }

        // Idempotency check by Stripe Event Id
        bool alreadyProcessed = await context.OrderStatusHistories
            .AsNoTracking()
            .AnyAsync(h => h.StripeEventId == stripeEvent.Id, cancellationToken);

        if (alreadyProcessed)
        {
            return Ok();
        }

        if (string.Equals(stripeEvent.Type, EventTypes.PaymentIntentCanceled, StringComparison.Ordinal))
        {
            if (stripeEvent.Data.Object is PaymentIntent canceledPi)
            {
                await HandlePaymentIntentCanceledAsync(canceledPi, stripeEvent.Id, cancellationToken);
            }
            return Ok();
        }

        if (stripeEvent.Data.Object is not Session session)
        {
            return Ok();
        }

        int orderId = 0;
        if (session.Metadata != null && session.Metadata.TryGetValue("order_id", out string? metaOrderId))
        {
            int.TryParse(metaOrderId, out orderId);
        }
        if (orderId <= 0 && !string.IsNullOrWhiteSpace(session.ClientReferenceId))
        {
            int.TryParse(session.ClientReferenceId, out orderId);
        }
        if (orderId <= 0)
        {
            return Ok();
        }

        var order = await context.Orders
            .Include(o => o.ChefProfile)
            .Include(o => o.Payment)
            .Include(o => o.StatusHistories)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);

        if (order is null)
        {
            return Ok();
        }

        if (string.Equals(stripeEvent.Type, EventTypes.CheckoutSessionCompleted, StringComparison.Ordinal))
        {
            if (order.Status == "PendingPayment")
            {
                var (isAuthorizedOrPaid, isCaptured, paymentIntentId, verifiedSessionId) =
                    await stripePaymentService.VerifyCheckoutSessionStatusAsync(session.Id, order.Id, cancellationToken);

                if (!isAuthorizedOrPaid)
                {
                    return Ok();
                }

                string stripeRef = paymentIntentId ?? verifiedSessionId ?? session.Id;
                if (isCaptured)
                {
                    order.AppendPaymentEvent("Paid", order.UserId, $"Stripe session {session.Id}", stripeEvent.Id);
                    order.AppendStatusEvent("Pending", order.UserId, "Card payment confirmed via Stripe webhook");

                    if (order.Payment is not null)
                    {
                        order.Payment.Status = "Paid";
                        order.Payment.StripeReference = stripeRef;
                    }
                }
                else
                {
                    order.AppendPaymentEvent("Authorized", order.UserId, $"Card hold authorized (Stripe {stripeRef})", stripeEvent.Id);
                    order.AppendStatusEvent("Pending", order.UserId, "Order placed with held card payment — awaiting chef acceptance");

                    if (order.Payment is not null)
                    {
                        order.Payment.Status = "Authorized";
                        order.Payment.StripeReference = stripeRef;
                    }
                }

                // Clear the customer's cart once payment/authorization succeeds
                var carts = await context.Carts
                    .Include(c => c.Items)
                    .Where(c => c.UserId == order.UserId && c.ChefProfileId == order.ChefProfileId)
                    .ToListAsync(cancellationToken);

                foreach (var cart in carts)
                {
                    context.CartItems.RemoveRange(cart.Items);
                    context.Carts.Remove(cart);
                }

                await context.SaveChangesAsync(cancellationToken);

                if (isCaptured)
                {
                    await loyaltyPointsService.AwardOrderEarnedPointsAsync(order.Id, cancellationToken);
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
                        "/ChefDashboard/Orders",
                        cancellationToken);
                }

                string customerMsg = isCaptured
                    ? $"Payment confirmed for order #{order.Reference} ({order.Total:0.00} EGP)!"
                    : $"Order #{order.Reference} placed ({pickupSummary})! {order.Total:0.00} EGP is held on your card until {order.ChefProfile?.KitchenName ?? "the kitchen"} accepts.";

                await notificationService.NotifyAsync(
                    order.UserId,
                    "Order",
                    customerMsg,
                    $"/Orders/Track/{order.Id}",
                    cancellationToken);
            }
        }
        else if (string.Equals(stripeEvent.Type, EventTypes.CheckoutSessionExpired, StringComparison.Ordinal))
        {
            if (order.Status == "PendingPayment")
            {
                order.AppendStatusEvent("Expired", null, "Stripe checkout session expired", stripeEvent.Id);
                if (order.Payment is not null && order.Payment.Status == "Pending")
                {
                    order.Payment.Status = "Expired";
                }
                await context.SaveChangesAsync(cancellationToken);
                await loyaltyPointsService.RestoreRedeemedPointsAsync(order.Id, cancellationToken);
            }
        }

        return Ok();
    }

    private async Task HandlePaymentIntentCanceledAsync(
        PaymentIntent canceledPi,
        string stripeEventId,
        CancellationToken cancellationToken)
    {
        int orderId = 0;
        if (canceledPi.Metadata != null && canceledPi.Metadata.TryGetValue("order_id", out string? metaOrderId))
        {
            int.TryParse(metaOrderId, out orderId);
        }

        Order? order = orderId > 0
            ? await context.Orders
                .Include(o => o.ChefProfile)
                .Include(o => o.Payment)
                .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken)
            : await context.Orders
                .Include(o => o.ChefProfile)
                .Include(o => o.Payment)
                .FirstOrDefaultAsync(o => o.Payment != null && o.Payment.StripeReference == canceledPi.Id, cancellationToken);

        if (order is null) return;

        if (string.Equals(order.Status, "Pending", StringComparison.OrdinalIgnoreCase)
            && string.Equals(order.PaymentStatus, "Authorized", StringComparison.OrdinalIgnoreCase))
        {
            order.CancellationReason = "Card authorization hold expired before chef acceptance";
            order.AppendStatusEvent("Expired", null, order.CancellationReason, stripeEventId);
            order.AppendPaymentEvent("Released", null, "Uncaptured Stripe hold expired/canceled", stripeEventId);
            if (order.Payment is not null)
            {
                order.Payment.Status = "Released";
            }

            await context.SaveChangesAsync(cancellationToken);
            await loyaltyPointsService.RestoreRedeemedPointsAsync(order.Id, cancellationToken);

            await notificationService.NotifyAsync(
                order.UserId,
                "Refund",
                $"Your scheduled order #{order.Reference} expired before kitchen acceptance. Your held card payment of {order.Total:0.00} EGP has been released.",
                $"/Orders/Track/{order.Id}",
                cancellationToken);
        }
    }
}
