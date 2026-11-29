using depiR5gp.Models.Refunds;
using depiR5gp.Models.Users;
using depiR5gp.Repositories.Interfaces;
using depiR5gp.Services.Interfaces;
using depiR5gp.ViewModels.AdminUsers;

namespace depiR5gp.Services.Implementations;

public class UserManagementService(IUnitOfWork unitOfWork) : IUserManagementService
{
    private const int PageSize = 10;
    private const int MaxReasonLength = 200; // UserStatusHistories.reason column size

    private static readonly string[] ManagedRoles = [AppRoles.Customer, AppRoles.Chef];

    public async Task<UserListVM> GetUsersAsync(UserListFilterVM filter)
    {
        filter.Query = filter.Query?.Trim();
        filter.Role = (filter.Role ?? "all").ToLowerInvariant();
        filter.Status = (filter.Status ?? "all").ToLowerInvariant();

        var (items, total) = await unitOfWork.Users.GetPagedAsync(filter, PageSize);

        var model = new UserListVM
        {
            Items = items,
            Filter = filter,
            TotalCount = total,
            PageSize = PageSize
        };
        model.Page = Math.Clamp(filter.Page, 1, model.TotalPages);

        return model;
    }

    public async Task<(bool IsSuccess, string Message)> ChangeStatusAsync(int adminId, ChangeUserStatusVM model)
    {
        if (!Enum.IsDefined(model.NewStatus))
        {
            return (false, "Invalid account status.");
        }

        if (model.UserId == adminId)
        {
            return (false, "You cannot change the status of your own account.");
        }

        var user = await unitOfWork.Users.GetByIdAsync(model.UserId);
        if (user is null)
        {
            return (false, "User not found.");
        }

        if (!await unitOfWork.Users.IsInAnyRoleAsync(user.Id, ManagedRoles))
        {
            return (false, "Only customer and chef accounts can be managed here.");
        }

        if (user.Status == model.NewStatus)
        {
            return (false, $"This account is already {Describe(model.NewStatus)}.");
        }

        string? reason = model.BuildReason();

        if (model.NewStatus != UserStatus.Active && string.IsNullOrWhiteSpace(reason))
        {
            return (false, "A reason is required to suspend or deactivate an account.");
        }

        if (reason is { Length: > MaxReasonLength })
        {
            return (false, $"The reason must be {MaxReasonLength} characters or fewer.");
        }

        var effectiveStatus = model.NewStatus;
        bool rotateSecurityStamp = true;

        var chef = await unitOfWork.Chefs.GetByUserIdAsync(user.Id);
        if (chef is not null && model.NewStatus == UserStatus.Suspended)
        {
            chef.IsAcceptingOrders = false;
            chef.ManualAvailabilityOverride = false;
            unitOfWork.Chefs.Update(chef);

            var openOrders = await unitOfWork.Orders.GetOpenOrdersByChefAsync(chef.Id);
            foreach (var order in openOrders.Where(o => o.Status is "Pending" or "Accepted"))
            {
                order.CancellationReason = "Kitchen suspended by platform administration";
                order.AppendStatusEvent("Rejected", adminId, "Kitchen suspended by platform administration");

                if (string.Equals(order.PaymentMethod, "Card", StringComparison.OrdinalIgnoreCase)
                    && string.Equals(order.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase))
                {
                    if (!order.RefundRequests.Any(r => r.Status == "Requested" || r.Status == "Approved"))
                    {
                        await unitOfWork.Orders.AddRefundRequestAsync(new RefundRequest
                        {
                            OrderId = order.Id,
                            UserId = order.UserId,
                            Reason = "Kitchen suspended by platform administration",
                            Status = "Requested",
                            Amount = order.Total,
                            RequestedAt = DateTime.UtcNow
                        });
                    }
                    order.AppendPaymentEvent("RefundQueued", adminId, "Automatic refund queued on kitchen suspension");
                }
                else if (string.Equals(order.PaymentMethod, "Cash", StringComparison.OrdinalIgnoreCase))
                {
                    order.AppendPaymentEvent("PaymentVoided", adminId, "Cash order voided on kitchen suspension");
                    if (order.Payment is not null)
                    {
                        order.Payment.Status = "Voided";
                    }
                }
            }

            if (openOrders.Any(o => o.Status is "Preparing" or "Ready"))
            {
                effectiveStatus = UserStatus.SuspensionPending;
                rotateSecurityStamp = false;
            }
        }
        else if (chef is not null && model.NewStatus == UserStatus.Active)
        {
            if (chef.ManualAvailabilityOverride == false)
            {
                chef.ManualAvailabilityOverride = null;
                chef.IsAcceptingOrders = true;
                unitOfWork.Chefs.Update(chef);
            }
        }

        user.Status = effectiveStatus;

        // Rotating the security stamp invalidates every auth cookie issued to this user;
        // skipped for SuspensionPending so the chef can finish Preparing/Ready orders.
        if (rotateSecurityStamp)
        {
            user.SecurityStamp = Guid.NewGuid().ToString();
        }

        await unitOfWork.Users.AddStatusHistoryAsync(new UserStatusHistory
        {
            UserId = user.Id,
            ChangedByUserId = adminId,
            Status = effectiveStatus,
            Reason = reason,
            ChangedAt = DateTime.UtcNow
        });

        // Status, security stamp and audit row are saved in a single transaction
        await unitOfWork.SaveChangesAsync();

        string name = $"{user.FirstName} {user.LastName}".Trim();
        return (true, effectiveStatus switch
        {
            UserStatus.Active => $"{name}'s account has been reactivated.",
            UserStatus.SuspensionPending => $"{name}'s kitchen is paused and Pending/Accepted orders were rejected. Account is SuspensionPending until active orders complete.",
            UserStatus.Suspended => $"{name}'s account has been suspended and their sessions revoked.",
            _ => $"{name}'s account has been deactivated and their sessions revoked."
        });
    }

    public async Task CompleteDeferredChefSuspensionIfReadyAsync(int chefProfileId)
    {
        var chef = await unitOfWork.Chefs.GetByIdWithDetailsAsync(chefProfileId);
        if (chef?.User is null || chef.User.Status != UserStatus.SuspensionPending)
        {
            return;
        }

        var remainingOpen = await unitOfWork.Orders.GetOpenOrdersByChefAsync(chefProfileId);
        if (remainingOpen.Any(o => o.Status is "Preparing" or "Ready"))
        {
            return;
        }

        chef.User.Status = UserStatus.Suspended;
        chef.User.SecurityStamp = Guid.NewGuid().ToString();

        await unitOfWork.Users.AddStatusHistoryAsync(new UserStatusHistory
        {
            UserId = chef.User.Id,
            ChangedByUserId = null,
            Status = UserStatus.Suspended,
            Reason = "Deferred chef suspension completed after final active order",
            ChangedAt = DateTime.UtcNow
        });

        await unitOfWork.SaveChangesAsync();
    }

    private static string Describe(UserStatus status) => status switch
    {
        UserStatus.Active => "active",
        UserStatus.SuspensionPending => "pending suspension",
        UserStatus.Suspended => "suspended",
        _ => "deactivated"
    };
}
