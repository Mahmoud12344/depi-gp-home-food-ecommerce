using depiR5gp.Models.Chefs;
using depiR5gp.Models.Payments;
using depiR5gp.Models.Refunds;
using depiR5gp.Repositories.Interfaces;
using depiR5gp.Services.Interfaces;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace depiR5gp.Services.Implementation
{
    public class AdminService : IAdminService
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IStripePaymentService _stripePaymentService;
        private readonly ILoyaltyPointsService _loyaltyPointsService;
        private readonly INotificationService _notificationService;

        public AdminService(
            IUnitOfWork unitOfWork,
            IStripePaymentService stripePaymentService,
            ILoyaltyPointsService loyaltyPointsService,
            INotificationService notificationService)
        {
            _unitOfWork = unitOfWork;
            _stripePaymentService = stripePaymentService;
            _loyaltyPointsService = loyaltyPointsService;
            _notificationService = notificationService;
        }

        public async Task<List<ChefProfile>> GetChefApplicationsAsync(string? status = null)
        {
            return await _unitOfWork.Chefs.GetApplicationsAsync(status);
        }

        public async Task<ChefProfile?> GetChefApplicationAsync(int id)
        {
            return await _unitOfWork.Chefs.GetByIdWithDetailsAsync(id);
        }

        public async Task<bool> ApproveApplicationAsync(int id, string? approvalNotes)
        {
            var chefProfile = await _unitOfWork.Chefs.GetByIdAsync(id);
            if (chefProfile == null || chefProfile.Status != "Pending") return false;

            chefProfile.Status = "Approved";
            chefProfile.ApprovalNotes = approvalNotes?.Trim();
            chefProfile.RejectionReason = null;
            chefProfile.IsAcceptingOrders = true;

            _unitOfWork.Chefs.Update(chefProfile);
            await _unitOfWork.SaveChangesAsync();

            await _notificationService.NotifyAsync(
                chefProfile.UserId,
                "Chef",
                $"Congratulations! Your kitchen '{chefProfile.KitchenName}' has been approved and is now live.",
                "/ChefDashboard");

            return true;
        }

        public async Task<bool> RejectApplicationAsync(int id, string rejectionReason)
        {
            if (string.IsNullOrWhiteSpace(rejectionReason)) return false;

            var chefProfile = await _unitOfWork.Chefs.GetByIdAsync(id);
            if (chefProfile == null || chefProfile.Status != "Pending") return false;

            chefProfile.Status = "Rejected";
            chefProfile.RejectionReason = rejectionReason.Trim();

            _unitOfWork.Chefs.Update(chefProfile);
            await _unitOfWork.SaveChangesAsync();

            await _notificationService.NotifyAsync(
                chefProfile.UserId,
                "Chef",
                $"Your kitchen application was rejected: {chefProfile.RejectionReason}",
                "/Chefs/Onboarding");

            return true;
        }

        public async Task<List<RefundRequest>> GetRefundRequestsAsync(string? status = null)
        {
            return await _unitOfWork.Orders.GetRefundRequestsAsync(status);
        }

        public async Task<(bool Success, string Message)> ApproveRefundAsync(int id, int? adminUserId)
        {
            var refund = await _unitOfWork.Orders.GetRefundRequestByIdWithOrderAsync(id);
            if (refund is null || refund.Status != "Requested")
            {
                return (false, "Queued refund request not found or already processed.");
            }

            string? stripeRef = refund.Order.Payment?.StripeReference;
            var (success, refundId, errorMessage) = await _stripePaymentService.CreateRefundAsync(stripeRef ?? string.Empty, refund.Amount);
            if (!success)
            {
                refund.ResultLog = $"Stripe refund failed: {errorMessage}";
                await _unitOfWork.SaveChangesAsync();
                return (false, $"Stripe refund failed: {errorMessage}");
            }

            refund.Status = "Approved";
            refund.Decision = "Approved";
            refund.DecidedByUserId = adminUserId;
            refund.DecidedAt = DateTime.UtcNow;
            refund.StripeRefundRef = refundId;
            refund.ResultLog = $"Stripe refund succeeded ({refundId})";

            refund.Order.AppendPaymentEvent("Refunded", adminUserId, $"Stripe refund {refundId}");
            if (refund.Order.Payment is not null)
            {
                refund.Order.Payment.Status = "Refunded";
            }

            await _unitOfWork.SaveChangesAsync();
            await _loyaltyPointsService.HandleApprovedCardRefundAsync(refund.OrderId);

            await _notificationService.NotifyAsync(
                refund.UserId,
                "Refund",
                $"Your refund of {refund.Amount:N2} EGP for order #{refund.Order.Reference} has been approved and issued.",
                $"/Orders/Track/{refund.OrderId}");

            return (true, $"Refund for Order #{refund.Order.Reference} ({refund.Amount:N2} EGP) processed in Stripe ({refundId}).");
        }

        public async Task<(bool Success, string Message)> RejectRefundAsync(int id, int? adminUserId, string? rejectionReason)
        {
            var refund = await _unitOfWork.Orders.GetRefundRequestByIdWithOrderAsync(id);
            if (refund is null || refund.Status != "Requested")
            {
                return (false, "Queued refund request not found or already processed.");
            }

            string? cleanReason = string.IsNullOrWhiteSpace(rejectionReason) ? null : rejectionReason.Trim();
            if (cleanReason is { Length: > 1000 }) cleanReason = cleanReason[..1000];

            refund.Status = "Rejected";
            refund.Decision = "Rejected";
            refund.DecisionReason = cleanReason;
            refund.DecidedByUserId = adminUserId;
            refund.DecidedAt = DateTime.UtcNow;
            refund.ResultLog = "Rejected by Admin";

            refund.Order.AppendPaymentEvent("RefundRejected", adminUserId, cleanReason ?? "Refund rejected by Admin");

            await _unitOfWork.SaveChangesAsync();

            await _notificationService.NotifyAsync(
                refund.UserId,
                "Refund",
                $"Your refund request for order #{refund.Order.Reference} was rejected{(string.IsNullOrWhiteSpace(cleanReason) ? "." : $": {cleanReason}")}",
                $"/Orders/Track/{refund.OrderId}");

            return (true, $"Refund for Order #{refund.Order.Reference} has been rejected.");
        }

        public async Task<(bool Success, string Message)> ApprovePayoutAsync(int payoutId)
        {
            var payout = await _unitOfWork.Orders.GetPayoutByIdWithChefAsync(payoutId);
            if (payout is null || !string.Equals(payout.Status, "Pending", StringComparison.OrdinalIgnoreCase))
            {
                return (false, "Pending payout request not found or already processed.");
            }

            var chef = payout.ChefProfile;
            if (chef is null || !chef.IsStripeOnboarded || string.IsNullOrWhiteSpace(chef.StripeAccountId))
            {
                return (false, "Chef has not completed Stripe Connect onboarding yet.");
            }

            string refCode = payout.Reference ?? $"PAYOUT-{payout.Id:D4}";
            var (success, transferId, errorMessage) = await _stripePaymentService.CreateConnectTransferAsync(
                chef.StripeAccountId,
                payout.Amount,
                refCode);

            if (!success || string.IsNullOrWhiteSpace(transferId))
            {
                return (false, $"Stripe Connect transfer failed: {errorMessage}");
            }

            payout.Status = "Completed";
            payout.StripeTransferId = transferId;
            payout.DecidedAt = DateTime.UtcNow;
            payout.Reference = $"Stripe Connect | {refCode}";
            if (payout.Reference.Length > 100) payout.Reference = payout.Reference[..100];
            _unitOfWork.Payouts.Update(payout);

            await _unitOfWork.LedgerEntries.AddAsync(new LedgerEntry
            {
                ChefProfileId = chef.Id,
                PayoutId = payout.Id,
                Type = "Payout",
                Amount = -payout.Amount,
                CreatedAt = DateTime.UtcNow
            });

            await _unitOfWork.SaveChangesAsync();

            await _notificationService.NotifyAsync(
                chef.UserId,
                "Payout",
                $"Your payout of {payout.Amount:N2} EGP has been approved and transferred!",
                "/ChefDashboard/Wallet");

            return (true, $"Transferred {payout.Amount:N2} EGP to {chef.KitchenName} via Stripe Connect ({transferId}).");
        }

        public async Task<(bool Success, string Message)> RejectPayoutAsync(int payoutId, string? rejectionReason)
        {
            var payout = await _unitOfWork.Orders.GetPayoutByIdWithChefAsync(payoutId);
            if (payout is null || !string.Equals(payout.Status, "Pending", StringComparison.OrdinalIgnoreCase))
            {
                return (false, "Pending payout request not found or already processed.");
            }

            string? cleanReason = string.IsNullOrWhiteSpace(rejectionReason) ? null : rejectionReason.Trim();
            if (cleanReason is { Length: > 500 }) cleanReason = cleanReason[..500];

            payout.Status = "Rejected";
            payout.RejectionReason = cleanReason;
            payout.DecidedAt = DateTime.UtcNow;
            _unitOfWork.Payouts.Update(payout);

            await _unitOfWork.SaveChangesAsync();

            if (payout.ChefProfile is not null)
            {
                await _notificationService.NotifyAsync(
                    payout.ChefProfile.UserId,
                    "Payout",
                    $"Your payout request ({payout.Amount:N2} EGP) was rejected{(string.IsNullOrWhiteSpace(cleanReason) ? "." : $": {cleanReason}")}",
                    "/ChefDashboard/Wallet");
            }

            return (true, $"Payout request {payout.Reference ?? $"#{payout.Id}"} has been rejected.");
        }
    }
}