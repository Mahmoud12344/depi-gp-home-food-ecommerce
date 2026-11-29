using depiR5gp.Models.Orders;
using depiR5gp.Models.Payments;
using depiR5gp.Models.Refunds;

namespace depiR5gp.Repositories.Interfaces;

public interface IOrderRepository : IGenericRepository<Order>
{
    Task<List<Order>> GetValidOrdersWithChefAsync(DateTime? startDate = null, CancellationToken cancellationToken = default);
    Task<decimal> GetTotalRevenueAsync(DateTime? startDate = null, CancellationToken cancellationToken = default);
    Task<int> GetValidOrdersCountAsync(DateTime? startDate = null, CancellationToken cancellationToken = default);
    Task<List<Payout>> GetPayoutsWithDetailsAsync(CancellationToken cancellationToken = default);
    Task<Payout?> GetPayoutByIdWithChefAsync(int payoutId, CancellationToken cancellationToken = default);
    Task<List<Order>> GetOpenOrdersByChefAsync(int chefProfileId, CancellationToken cancellationToken = default);
    Task AddRefundRequestAsync(RefundRequest refundRequest, CancellationToken cancellationToken = default);
    Task<List<RefundRequest>> GetRefundRequestsAsync(string? status = null, CancellationToken cancellationToken = default);
    Task<RefundRequest?> GetRefundRequestByIdWithOrderAsync(int id, CancellationToken cancellationToken = default);
}


