using depiR5gp.Data;
using depiR5gp.Models.Orders;
using depiR5gp.Models.Platform;
using depiR5gp.Models.ReviewsLoyalty;
using depiR5gp.Models.Users;
using depiR5gp.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace depiR5gp.Services.Implementations;

public class LoyaltyPointsService(ApplicationDbContext context) : ILoyaltyPointsService
{
    public (int PointsToRedeem, decimal DiscountEgp) CalculateRedemption(
        decimal subtotal,
        int availablePoints,
        PlatformSettings settings)
    {
        if (subtotal <= 0m || availablePoints <= 0 || settings.PointsCapPercent <= 0 || settings.EgpValuePerPoint <= 0m)
        {
            return (0, 0m);
        }

        decimal maxDiscountByCap = Math.Round(subtotal * (settings.PointsCapPercent / 100m), 2, MidpointRounding.AwayFromZero);
        int maxPointsByCap = (int)Math.Floor(maxDiscountByCap / settings.EgpValuePerPoint);
        int pointsToRedeem = Math.Clamp(Math.Min(availablePoints, maxPointsByCap), 0, availablePoints);

        if (pointsToRedeem <= 0)
        {
            return (0, 0m);
        }

        decimal discountEgp = Math.Min(
            subtotal,
            Math.Round(pointsToRedeem * settings.EgpValuePerPoint, 2, MidpointRounding.AwayFromZero));

        return (pointsToRedeem, discountEgp);
    }

    public async Task RecordRedemptionAsync(
        Order order,
        AppUser user,
        int pointsToRedeem,
        CancellationToken cancellationToken = default)
    {
        if (pointsToRedeem <= 0) return;

        bool alreadyRecorded = await context.PointsLedgers
            .AsNoTracking()
            .AnyAsync(p => p.OrderId == order.Id && p.Type == "Redeemed", cancellationToken);
        if (alreadyRecorded) return;

        user.PointsBalance = Math.Max(0, user.PointsBalance - pointsToRedeem);
        context.PointsLedgers.Add(new PointsLedger
        {
            UserId = user.Id,
            OrderId = order.Id,
            Points = -pointsToRedeem,
            Type = "Redeemed",
            CreatedAt = DateTime.UtcNow
        });

        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task AwardOrderEarnedPointsAsync(int orderId, CancellationToken cancellationToken = default)
    {
        bool alreadyEarned = await context.PointsLedgers
            .AsNoTracking()
            .AnyAsync(p => p.OrderId == orderId && p.Type == "Earned", cancellationToken);
        if (alreadyEarned) return;

        var order = await context.Orders
            .Include(o => o.User)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);
        if (order?.User is null) return;

        var settings = await context.PlatformSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken) ?? new PlatformSettings();

        if (settings.EgpPerPointEarned <= 0) return;

        decimal netAmount = Math.Max(0m, order.Subtotal - order.PointsDiscount);
        int earnedPoints = (int)Math.Floor(netAmount / settings.EgpPerPointEarned);
        if (earnedPoints <= 0) return;

        order.User.PointsBalance += earnedPoints;
        context.PointsLedgers.Add(new PointsLedger
        {
            UserId = order.UserId,
            OrderId = order.Id,
            Points = earnedPoints,
            Type = "Earned",
            CreatedAt = DateTime.UtcNow
        });

        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task HandleApprovedCardRefundAsync(int orderId, CancellationToken cancellationToken = default)
    {
        var order = await context.Orders
            .Include(o => o.User)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);
        if (order?.User is null || !string.Equals(order.PaymentMethod, "Card", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var orderLedger = await context.PointsLedgers
            .Where(p => p.OrderId == orderId)
            .ToListAsync(cancellationToken);

        bool changed = false;

        // 1. Revoke any points earned from this order
        int earnedPoints = orderLedger.Where(p => p.Type == "Earned").Sum(p => p.Points);
        if (earnedPoints > 0 && !orderLedger.Any(p => p.Type == "Revoked"))
        {
            order.User.PointsBalance = Math.Max(0, order.User.PointsBalance - earnedPoints);
            context.PointsLedgers.Add(new PointsLedger
            {
                UserId = order.UserId,
                OrderId = order.Id,
                Points = -earnedPoints,
                Type = "Revoked",
                CreatedAt = DateTime.UtcNow
            });
            changed = true;
        }

        // 2. Return any points redeemed on this order
        int redeemedPoints = orderLedger.Where(p => p.Type == "Redeemed").Sum(p => Math.Abs(p.Points));
        if (redeemedPoints > 0 && !orderLedger.Any(p => p.Type == "RefundReturned"))
        {
            order.User.PointsBalance += redeemedPoints;
            context.PointsLedgers.Add(new PointsLedger
            {
                UserId = order.UserId,
                OrderId = order.Id,
                Points = redeemedPoints,
                Type = "RefundReturned",
                CreatedAt = DateTime.UtcNow
            });
            changed = true;
        }

        if (changed)
        {
            await context.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task RestoreRedeemedPointsAsync(int orderId, CancellationToken cancellationToken = default)
    {
        var order = await context.Orders
            .Include(o => o.User)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);
        if (order?.User is null) return;

        var orderLedger = await context.PointsLedgers
            .Where(p => p.OrderId == orderId)
            .ToListAsync(cancellationToken);

        int redeemedPoints = orderLedger.Where(p => p.Type == "Redeemed").Sum(p => Math.Abs(p.Points));
        if (redeemedPoints > 0 && !orderLedger.Any(p => p.Type == "RefundReturned"))
        {
            order.User.PointsBalance += redeemedPoints;
            context.PointsLedgers.Add(new PointsLedger
            {
                UserId = order.UserId,
                OrderId = order.Id,
                Points = redeemedPoints,
                Type = "RefundReturned",
                CreatedAt = DateTime.UtcNow
            });
            await context.SaveChangesAsync(cancellationToken);
        }
    }
}
