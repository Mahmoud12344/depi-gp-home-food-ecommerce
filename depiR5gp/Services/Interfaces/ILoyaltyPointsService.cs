using depiR5gp.Models.Orders;
using depiR5gp.Models.Platform;
using depiR5gp.Models.Users;

namespace depiR5gp.Services.Interfaces;

public interface ILoyaltyPointsService
{
    (int PointsToRedeem, decimal DiscountEgp) CalculateRedemption(decimal subtotal, int availablePoints, PlatformSettings settings);
    Task RecordRedemptionAsync(Order order, AppUser user, int pointsToRedeem, CancellationToken cancellationToken = default);
    Task AwardOrderEarnedPointsAsync(int orderId, CancellationToken cancellationToken = default);
    Task HandleApprovedCardRefundAsync(int orderId, CancellationToken cancellationToken = default);
    Task RestoreRedeemedPointsAsync(int orderId, CancellationToken cancellationToken = default);
}
