using depiR5gp.Models.Orders;
using depiR5gp.Models.Payments;
using depiR5gp.Repositories.Interfaces;
using depiR5gp.Services.Interfaces;

namespace depiR5gp.Services.Implementations;

public class ChefBalanceService(IUnitOfWork unitOfWork) : IChefBalanceService
{
    public ChefBalanceSnapshot ComputeBalance(
        int chefProfileId,
        IEnumerable<Order> completedOrders,
        IEnumerable<Payout> payouts,
        decimal fallbackCommissionRate)
    {
        decimal normalizedFallback = fallbackCommissionRate > 1m
            ? Math.Round(fallbackCommissionRate / 100m, 4)
            : fallbackCommissionRate;

        decimal cardEarningsNet = 0m;
        decimal cashCommissionOwed = 0m;

        foreach (var order in completedOrders)
        {
            if (order.ChefProfileId != chefProfileId || !string.Equals(order.Status, "Completed", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (string.Equals(order.PaymentMethod, "Cash", StringComparison.OrdinalIgnoreCase))
            {
                decimal cashCommission = order.CommissionAmount > 0m
                    ? order.CommissionAmount
                    : Math.Round(order.Total * normalizedFallback, 2, MidpointRounding.AwayFromZero);
                cashCommissionOwed += cashCommission;
            }
            else
            {
                cardEarningsNet += Math.Max(0m, order.Total - order.CommissionAmount);
            }
        }

        var chefPayouts = payouts.Where(p => p.ChefProfileId == chefProfileId).ToList();
        decimal disbursedPayouts = chefPayouts
            .Where(p => string.Equals(p.Status, "Completed", StringComparison.OrdinalIgnoreCase))
            .Sum(p => p.Amount);
        decimal pendingPayouts = chefPayouts
            .Where(p => string.Equals(p.Status, "Pending", StringComparison.OrdinalIgnoreCase))
            .Sum(p => p.Amount);
        bool hasPending = chefPayouts
            .Any(p => string.Equals(p.Status, "Pending", StringComparison.OrdinalIgnoreCase));

        decimal committedPayouts = Math.Round(disbursedPayouts + pendingPayouts, 2, MidpointRounding.AwayFromZero);
        decimal rawBalance = Math.Round(cardEarningsNet - cashCommissionOwed - committedPayouts, 2, MidpointRounding.AwayFromZero);
        decimal availableBalance = rawBalance > 0m ? rawBalance : 0m;
        decimal debtCarriedForward = rawBalance < 0m ? Math.Abs(rawBalance) : 0m;

        return new ChefBalanceSnapshot(
            ChefProfileId: chefProfileId,
            CardEarningsNet: Math.Round(cardEarningsNet, 2, MidpointRounding.AwayFromZero),
            CashCommissionOwed: Math.Round(cashCommissionOwed, 2, MidpointRounding.AwayFromZero),
            DisbursedPayouts: Math.Round(disbursedPayouts, 2, MidpointRounding.AwayFromZero),
            PendingPayouts: Math.Round(pendingPayouts, 2, MidpointRounding.AwayFromZero),
            CommittedPayouts: committedPayouts,
            RawBalance: rawBalance,
            AvailableBalance: availableBalance,
            DebtCarriedForward: debtCarriedForward,
            HasPendingPayout: hasPending);
    }

    public async Task<ChefBalanceSnapshot> GetBalanceAsync(int chefProfileId, CancellationToken cancellationToken = default)
    {
        var settings = await unitOfWork.PlatformSettingRepository.GetAllAsync();
        decimal fallbackRate = settings.FirstOrDefault()?.CommissionRate ?? 0.15m;

        var completedOrders = await unitOfWork.Orders.FindAsync(
            o => o.ChefProfileId == chefProfileId && o.Status == "Completed");
        var payouts = await unitOfWork.Payouts.FindAsync(
            p => p.ChefProfileId == chefProfileId && (p.Status == "Pending" || p.Status == "Completed"));

        return ComputeBalance(chefProfileId, completedOrders, payouts, fallbackRate);
    }
}
