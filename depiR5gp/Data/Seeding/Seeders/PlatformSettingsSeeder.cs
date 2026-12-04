using depiR5gp.Models.Platform;
using depiR5gp.Models.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace depiR5gp.Data.Seeding.Seeders;

/// <summary>
/// Seeds the initial platform settings and baseline AI knowledge-base FAQs.
/// </summary>
public class PlatformSettingsSeeder : ISeeder
{
    public SeedTier Tier => SeedTier.Core;
    public int Order => 2;

    public async Task SeedAsync(SeedContext context)
    {
        if (!await context.DbContext.PlatformSettings.AnyAsync(context.CancellationToken))
        {
            context.DbContext.PlatformSettings.Add(new PlatformSettings
            {
                UpdatedByUserId = null,
                CommissionRate = 0.12m,
                RefundWindowHours = 24,
                UpdatedAt = DateTime.UtcNow
            });
            await context.DbContext.SaveChangesAsync(context.CancellationToken);
            context.Logger.LogInformation("Seeded platform settings with a 12% commission rate.");
        }

        if (!await context.DbContext.Faqs.AnyAsync(context.CancellationToken))
        {
            var now = DateTime.UtcNow;
            context.DbContext.Faqs.AddRange(
                new Faq
                {
                    Question = "[Ordering & Pickup] How does domestic kitchen counter pickup work?",
                    Answer = "Customers place an order online and pick up directly at the kitchen's neighborhood pickup counter in EGP with zero delivery fees. Once accepted, your order moves through Preparing and Ready with live notifications.",
                    UpdatedAt = now
                },
                new Faq
                {
                    Question = "[Pre-Orders & Payment Holds] Can I order when a chef is outside working hours, and when is my card charged?",
                    Answer = "Yes! Even when a kitchen is closed for immediate ASAP pickup, you can add dishes to your cart and schedule a pickup window during the chef's upcoming working hours up to 14 days ahead (unless the chef manually paused orders). For Card orders, Stripe authorizes and holds funds without charging until the chef accepts your order within Stripe's 7-day hold window.",
                    UpdatedAt = now
                },
                new Faq
                {
                    Question = "[Hygiene & Safety] What hygiene standards do domestic kitchens follow?",
                    Answer = "All registered domestic kitchens undergo verification of national ID and medical food handler certificates before their menus are visible on the platform.",
                    UpdatedAt = now
                },
                new Faq
                {
                    Question = "[Payments & Refunds] Can I cancel an order or get a refund if the chef declines?",
                    Answer = "Yes. Orders in Pending or Accepted status (before preparation starts) can be cancelled for free, and chefs may also decline before cooking. If your Card payment is still held, the authorization is released automatically with zero charge; if already captured after acceptance, a 100% automatic Stripe refund is issued immediately.",
                    UpdatedAt = now
                });
            await context.DbContext.SaveChangesAsync(context.CancellationToken);
            context.Logger.LogInformation("Seeded baseline platform FAQ entries.");
        }
    }
}
