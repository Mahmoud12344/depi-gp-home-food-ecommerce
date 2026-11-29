using depiR5gp.Models.Orders;
using depiR5gp.Models.Payments;

namespace depiR5gp.Services.Interfaces;

public sealed record ChefBalanceSnapshot(
    int ChefProfileId,
    decimal CardEarningsNet,
    decimal CashCommissionOwed,
    decimal DisbursedPayouts,
    decimal PendingPayouts,
    decimal CommittedPayouts,
    decimal RawBalance,
    decimal AvailableBalance,
    decimal DebtCarriedForward,
    bool HasPendingPayout);

public interface IChefBalanceService
{
    ChefBalanceSnapshot ComputeBalance(
        int chefProfileId,
        IEnumerable<Order> completedOrders,
        IEnumerable<Payout> payouts,
        decimal fallbackCommissionRate);

    Task<ChefBalanceSnapshot> GetBalanceAsync(int chefProfileId, CancellationToken cancellationToken = default);
}
