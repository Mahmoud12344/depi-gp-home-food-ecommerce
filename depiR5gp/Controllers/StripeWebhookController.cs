using depiR5gp.Data;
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
    ILoyaltyPointsService loyaltyPointsService,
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
                string stripeRef = session.PaymentIntentId ?? session.Id;
                order.AppendPaymentEvent("Paid", order.UserId, $"Stripe session {session.Id}", stripeEvent.Id);
                order.AppendStatusEvent("Pending", order.UserId, "Card payment confirmed via Stripe webhook");

                if (order.Payment is not null)
                {
                    order.Payment.Status = "Paid";
                    order.Payment.StripeReference = stripeRef;
                }

                // D5b: Clear the customer's cart only once payment succeeds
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
                await loyaltyPointsService.AwardOrderEarnedPointsAsync(order.Id, cancellationToken);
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
                await loyaltyPointsService.AwardOrderEarnedPointsAsync(order.Id, cancellationToken);
            }
        }

        return Ok();
    }
}
