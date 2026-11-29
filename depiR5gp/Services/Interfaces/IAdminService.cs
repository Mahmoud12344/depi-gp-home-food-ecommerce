using depiR5gp.Models.Chefs;
using depiR5gp.Models.Refunds;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace depiR5gp.Services.Interfaces
{
    public interface IAdminService
    {
        Task<List<ChefProfile>> GetChefApplicationsAsync(string? status = null);
        Task<ChefProfile?> GetChefApplicationAsync(int id);
        Task<bool> ApproveApplicationAsync(int id, string? approvalNotes);
        Task<bool> RejectApplicationAsync(int id, string rejectionReason);
        Task<List<RefundRequest>> GetRefundRequestsAsync(string? status = null);
        Task<(bool Success, string Message)> ApproveRefundAsync(int id, int? adminUserId);
        Task<(bool Success, string Message)> RejectRefundAsync(int id, int? adminUserId, string? rejectionReason);
        Task<(bool Success, string Message)> ApprovePayoutAsync(int payoutId);
        Task<(bool Success, string Message)> RejectPayoutAsync(int payoutId, string? rejectionReason);
    }
}