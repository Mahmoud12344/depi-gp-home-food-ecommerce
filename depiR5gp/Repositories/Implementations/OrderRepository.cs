using Microsoft.EntityFrameworkCore;
using depiR5gp.Data;
using depiR5gp.Models.Orders;
using depiR5gp.Models.Payments;
using depiR5gp.Models.Refunds;
using depiR5gp.Repositories.Interfaces;

namespace depiR5gp.Repositories.Implementations;

public class OrderRepository(ApplicationDbContext context) : GenericRepository<Order>(context), IOrderRepository
{
    public async Task<List<Order>> GetValidOrdersWithChefAsync(DateTime? startDate = null, CancellationToken cancellationToken = default)
    {
        var query = _dbSet
            .AsNoTracking()
            .Where(o => o.Status != "Cancelled" && o.Status != "Rejected")
            .Include(o => o.ChefProfile)
            .Include(o => o.User)
            .AsQueryable();

        if (startDate.HasValue)
        {
            query = query.Where(o => o.CreatedAt >= startDate.Value);
        }

        return await query.OrderByDescending(o => o.CreatedAt).ToListAsync(cancellationToken);
    }

    public async Task<List<Payout>> GetPayoutsWithDetailsAsync(CancellationToken cancellationToken = default)
    {
        return await _context.Payouts
            .AsNoTracking()
            .Include(p => p.ChefProfile)
            .Include(p => p.LedgerEntries)
            .OrderByDescending(p => p.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<Payout?> GetPayoutByIdWithChefAsync(int payoutId, CancellationToken cancellationToken = default)
    {
        return await _context.Payouts
            .Include(p => p.ChefProfile)
            .FirstOrDefaultAsync(p => p.Id == payoutId, cancellationToken);
    }

    public async Task<List<Order>> GetOpenOrdersByChefAsync(int chefProfileId, CancellationToken cancellationToken = default)
    {
        string[] openStatuses = ["Pending", "Accepted", "Preparing", "Ready"];
        return await _dbSet
            .Include(o => o.Payment)
            .Include(o => o.RefundRequests)
            .Include(o => o.StatusHistories)
            .Where(o => o.ChefProfileId == chefProfileId && openStatuses.Contains(o.Status))
            .ToListAsync(cancellationToken);
    }

    public async Task AddRefundRequestAsync(RefundRequest refundRequest, CancellationToken cancellationToken = default)
    {
        await _context.RefundRequests.AddAsync(refundRequest, cancellationToken);
    }

    public async Task<decimal> GetTotalRevenueAsync(DateTime? startDate = null, CancellationToken cancellationToken = default)
    {
        var query = _dbSet
            .AsNoTracking()
            .Where(o => o.Status != "Cancelled" && o.Status != "Rejected");

        if (startDate.HasValue)
        {
            query = query.Where(o => o.CreatedAt >= startDate.Value);
        }

        return await query.SumAsync(o => (decimal?)o.Total, cancellationToken) ?? 0m;
    }

    public async Task<int> GetValidOrdersCountAsync(DateTime? startDate = null, CancellationToken cancellationToken = default)
    {
        var query = _dbSet
            .AsNoTracking()
            .Where(o => o.Status != "Cancelled" && o.Status != "Rejected");

        if (startDate.HasValue)
        {
            query = query.Where(o => o.CreatedAt >= startDate.Value);
        }

        return await query.CountAsync(cancellationToken);
    }

    public async Task<List<RefundRequest>> GetRefundRequestsAsync(string? status = null, CancellationToken cancellationToken = default)
    {
        var query = _context.RefundRequests
            .AsNoTracking()
            .Include(r => r.Order)
                .ThenInclude(o => o.ChefProfile)
            .Include(r => r.Order)
                .ThenInclude(o => o.Payment)
            .Include(r => r.User)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(r => r.Status == status);
        }

        return await query
            .OrderByDescending(r => r.Status == "Requested")
            .ThenByDescending(r => r.RequestedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<RefundRequest?> GetRefundRequestByIdWithOrderAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _context.RefundRequests
            .Include(r => r.Order)
                .ThenInclude(o => o.Payment)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
    }
}


