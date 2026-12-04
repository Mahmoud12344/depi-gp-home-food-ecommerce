using System.Globalization;
using System.Security.Claims;
using depiR5gp.Data;
using depiR5gp.Models.Chefs;
using depiR5gp.Models.Orders;
using depiR5gp.Models.Payments;
using depiR5gp.Models.Users;
using depiR5gp.Services.Interfaces;
using depiR5gp.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace depiR5gp.Controllers;

[Authorize(Roles = AppRoles.Customer)]
public class CheckoutController(
    ApplicationDbContext context,
    UserManager<AppUser> userManager,
    IStripePaymentService stripePaymentService,
    ILoyaltyPointsService loyaltyPointsService,
    INotificationService notificationService,
    ILogger<CheckoutController> logger) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(int? cancelledOrderId = null)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();

        if (cancelledOrderId.HasValue)
        {
            TempData["InfoMessage"] = "Card payment was not completed. Your cart items are still saved.";
        }

        var cart = await LoadActiveCartAsync(user.Id);
        if (cart is null || cart.Items.Count == 0)
        {
            TempData["ErrorMessage"] = "Your shopping cart is empty.";
            return RedirectToAction("Index", "Cart");
        }

        var settings = await context.PlatformSettings
            .AsNoTracking()
            .FirstOrDefaultAsync() ?? new Models.Platform.PlatformSettings();

        var vm = BuildCheckoutPageVM(cart, user, settings, loyaltyPointsService);
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(CheckoutSubmitVM model)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();

        // Idempotency guard against double-clicks or duplicate form posts
        string submissionToken = string.IsNullOrWhiteSpace(model.SubmissionToken)
            ? Guid.NewGuid().ToString("N")
            : model.SubmissionToken.Trim();

        var existingOrder = await context.Orders
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.UserId == user.Id && o.SubmissionToken == submissionToken);
        if (existingOrder is not null)
        {
            return RedirectToAction("Confirmation", "Orders", new { id = existingOrder.Id });
        }

        var cart = await LoadActiveCartAsync(user.Id);
        if (cart is null || cart.Items.Count == 0)
        {
            TempData["ErrorMessage"] = "Your shopping cart is empty.";
            return RedirectToAction("Index", "Cart");
        }

        bool isCard = string.Equals(model.PaymentMethod?.Trim(), "card", StringComparison.OrdinalIgnoreCase);
        bool isCash = string.Equals(model.PaymentMethod?.Trim(), "cash", StringComparison.OrdinalIgnoreCase);
        if (!isCard && !isCash)
        {
            ModelState.AddModelError(nameof(model.PaymentMethod), "Please select Card or Cash payment.");
        }

        // Validate dish and kitchen availability
        var chef = cart.ChefProfile;
        bool asapOpen = ChefAvailabilityHelper.IsOpenForAsap(chef);
        var validSlots = BuildPickupSlotOptions(chef);

        if (chef.Status != "Approved"
            || chef.User.Status != UserStatus.Active
            || chef.ManualAvailabilityOverride == false
            || validSlots.Count == 0)
        {
            ModelState.AddModelError(string.Empty, "This kitchen is currently unavailable for new orders.");
        }

        foreach (var item in cart.Items)
        {
            if (item.Dish.IsArchived || !item.Dish.IsAvailable)
            {
                ModelState.AddModelError(string.Empty, $"\"{item.Dish.Name}\" is no longer available.");
            }
        }

        string selectedSlot = string.IsNullOrWhiteSpace(model.PickupSlot) ? (asapOpen ? "ASAP" : (validSlots.FirstOrDefault()?.Value ?? "ASAP")) : model.PickupSlot.Trim();
        if (string.Equals(selectedSlot, "ASAP", StringComparison.OrdinalIgnoreCase) && !asapOpen)
        {
            ModelState.AddModelError(nameof(model.PickupSlot), "ASAP pickup is currently closed. Please select a scheduled pickup slot during kitchen hours.");
        }
        else if (!validSlots.Any(s => string.Equals(s.Value, selectedSlot, StringComparison.Ordinal)))
        {
            ModelState.AddModelError(nameof(model.PickupSlot), "Please select a valid pickup time slot.");
        }

        var settings = await context.PlatformSettings
            .AsNoTracking()
            .FirstOrDefaultAsync() ?? new Models.Platform.PlatformSettings();

        if (!ModelState.IsValid)
        {
            var vm = BuildCheckoutPageVM(cart, user, settings, loyaltyPointsService);
            vm.CustomerName = model.CustomerName;
            vm.CustomerPhone = model.CustomerPhone;
            vm.CustomerEmail = model.CustomerEmail;
            vm.PickupSlot = selectedSlot;
            vm.OrderNotes = model.OrderNotes;
            vm.PaymentMethod = isCard ? "card" : "cash";
            vm.UsePoints = model.UsePoints;
            return View(vm);
        }

        // D13 / D13b: Snapshot current global commission rate from PlatformSettings
        decimal commissionRate = settings.CommissionRate;
        if (commissionRate > 1m) commissionRate = Math.Round(commissionRate / 100m, 4);

        decimal subtotal = cart.Items.Sum(i => i.Quantity * GetUnitPrice(i));
        var (pointsToRedeem, pointsDiscount) = model.UsePoints
            ? loyaltyPointsService.CalculateRedemption(subtotal, user.PointsBalance, settings)
            : (0, 0m);

        decimal total = Math.Max(0m, Math.Round(subtotal - pointsDiscount, 2, MidpointRounding.AwayFromZero));
        decimal commissionAmount = Math.Round(total * commissionRate, 2, MidpointRounding.AwayFromZero);

        string reference = $"HC-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
        string normalizedMethod = isCard ? "Card" : "Cash";

        var order = new Order
        {
            UserId = user.Id,
            ChefProfileId = cart.ChefProfileId,
            PaymentMethod = normalizedMethod,
            Reference = reference,
            SubmissionToken = submissionToken,
            Subtotal = subtotal,
            PointsDiscount = pointsDiscount,
            Total = total,
            CommissionRate = commissionRate,
            CommissionAmount = commissionAmount,
            DeliveryAddress = chef.Address ?? PickupAreas.NameOf(chef.Area),
            CustomerName = model.CustomerName.Trim(),
            CustomerPhone = model.CustomerPhone.Trim(),
            PickupSlot = selectedSlot == "ASAP" ? null : selectedSlot,
            OrderNotes = string.IsNullOrWhiteSpace(model.OrderNotes) ? null : model.OrderNotes.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        int lineNo = 1;
        foreach (var cartItem in cart.Items.OrderBy(i => i.Id))
        {
            var orderItem = new OrderItem
            {
                LineNo = lineNo++,
                DishId = cartItem.DishId,
                DishName = cartItem.Dish.Name,
                UnitPrice = GetUnitPrice(cartItem),
                Quantity = cartItem.Quantity,
                Note = cartItem.Note
            };

            foreach (var opt in cartItem.Options.Where(o => o.DishOption is not null))
            {
                orderItem.Options.Add(new OrderItemOption
                {
                    OptionName = opt.DishOption!.Name,
                    ExtraPrice = opt.DishOption.ExtraPrice
                });
            }

            order.Items.Add(orderItem);
        }

        order.Payment = new Payment
        {
            Amount = total,
            Status = "Pending"
        };

        if (isCard)
        {
            order.AppendStatusEvent("PendingPayment", user.Id, "Card checkout started");
            order.AppendPaymentEvent("Pending", user.Id, "Awaiting Stripe Checkout card authorization hold");
        }
        else
        {
            order.AppendStatusEvent("Pending", user.Id, "Cash on pickup order placed");
            order.AppendPaymentEvent("Pending", user.Id, "Cash due at pickup counter");

            // D2d / D5b: Cash orders clear cart immediately at checkout
            context.CartItems.RemoveRange(cart.Items);
            context.Carts.Remove(cart);
        }

        context.Orders.Add(order);
        await context.SaveChangesAsync();

        if (pointsToRedeem > 0)
        {
            await loyaltyPointsService.RecordRedemptionAsync(order, user, pointsToRedeem);
        }

        if (!isCard)
        {
            string pickupSummary = string.IsNullOrWhiteSpace(order.PickupSlot) ? "ASAP" : order.PickupSlot;
            await notificationService.NotifyAsync(
                cart.ChefProfile.UserId,
                "Order",
                $"New order #{order.Reference} ({pickupSummary} · {order.Total:0.00} EGP cash) received from {order.CustomerName ?? "a customer"}.",
                "/ChefDashboard/Orders");

            await notificationService.NotifyAsync(
                user.Id,
                "Order",
                $"Order #{order.Reference} ({order.Total:0.00} EGP) placed! Cash due at pickup ({pickupSummary}).",
                $"/Orders/Track/{order.Id}");
        }

        if (isCard)
        {
            try
            {
                var (sessionId, sessionUrl) = await stripePaymentService.CreateCheckoutSessionAsync(order, model.CustomerEmail);
                order.Payment.StripeReference = sessionId;
                await context.SaveChangesAsync();
                return Redirect(sessionUrl);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to initiate online card checkout for order {OrderReference}.", order.Reference);

                // Roll back the unsent PendingPayment order so the customer's cart and DB stay clean
                context.OrderStatusHistories.RemoveRange(order.StatusHistories);
                if (order.Payment is not null) context.Payments.Remove(order.Payment);
                context.OrderItems.RemoveRange(order.Items);
                context.Orders.Remove(order);
                await context.SaveChangesAsync();

                ModelState.AddModelError(string.Empty, "Online card payment is temporarily unavailable due to a connection issue. Please try again in a moment or select Cash On Pickup.");
                var retryVm = BuildCheckoutPageVM(cart, user, settings, loyaltyPointsService);
                retryVm.CustomerName = model.CustomerName;
                retryVm.CustomerPhone = model.CustomerPhone;
                retryVm.CustomerEmail = model.CustomerEmail;
                retryVm.PickupSlot = selectedSlot;
                retryVm.OrderNotes = model.OrderNotes;
                retryVm.PaymentMethod = "card";
                retryVm.UsePoints = model.UsePoints;
                return View(retryVm);
            }
        }

        return RedirectToAction("Confirmation", "Orders", new { id = order.Id });
    }

    private async Task<Models.Cart.Cart?> LoadActiveCartAsync(int userId)
    {
        return await context.Carts
            .Include(c => c.ChefProfile)
                .ThenInclude(cp => cp.User)
            .Include(c => c.ChefProfile)
                .ThenInclude(cp => cp.WorkingHours)
            .Include(c => c.Items)
                .ThenInclude(i => i.Dish)
            .Include(c => c.Items)
                .ThenInclude(i => i.Options)
                    .ThenInclude(o => o.DishOption)
            .Where(c => c.UserId == userId && c.GuestToken == null && c.Items.Any())
            .OrderByDescending(c => c.Id)
            .FirstOrDefaultAsync();
    }

    private static decimal GetUnitPrice(Models.Cart.CartItem item) =>
        item.Dish.Price + item.Options.Sum(o => o.DishOption?.ExtraPrice ?? 0m);

    private static CheckoutPageVM BuildCheckoutPageVM(
        Models.Cart.Cart cart,
        AppUser user,
        Models.Platform.PlatformSettings settings,
        ILoyaltyPointsService loyaltyPointsService)
    {
        var items = cart.Items.OrderBy(i => i.Id).Select(x => new CheckoutItemVM
        {
            CartItemId = x.Id,
            DishId = x.DishId,
            DishName = x.Dish.Name,
            ImageUrl = x.Dish.ImageUrl,
            Quantity = x.Quantity,
            UnitPrice = GetUnitPrice(x),
            Note = x.Note,
            SelectedOptions = x.Options
                .Where(o => o.DishOption != null)
                .Select(o => o.DishOption!.ExtraPrice > 0
                    ? $"{o.DishOption.Name} (+{o.DishOption.ExtraPrice:0.##} EGP)"
                    : o.DishOption.Name)
                .ToList()
        }).ToList();

        decimal subtotal = items.Sum(i => i.LineTotal);
        var (maxPts, maxDiscount) = loyaltyPointsService.CalculateRedemption(subtotal, user.PointsBalance, settings);
        var slotOptions = BuildPickupSlotOptions(cart.ChefProfile);
        var calendarDays = BuildPickupCalendarDays(cart.ChefProfile);
        bool isOpenNow = ChefAvailabilityHelper.IsOpenForAsap(cart.ChefProfile);

        return new CheckoutPageVM
        {
            SubmissionToken = Guid.NewGuid().ToString("N"),
            ChefProfileId = cart.ChefProfileId,
            KitchenName = cart.ChefProfile.KitchenName,
            KitchenAddress = cart.ChefProfile.Address ?? PickupAreas.NameOf(cart.ChefProfile.Area),
            IsKitchenOpenNow = isOpenNow,
            CustomerName = $"{user.FirstName} {user.LastName}".Trim(),
            CustomerPhone = user.PhoneNumber ?? string.Empty,
            CustomerEmail = user.Email ?? string.Empty,
            CustomerPhotoUrl = user.ProfileImagePath,
            PickupSlot = slotOptions.FirstOrDefault()?.Value ?? "ASAP",
            Subtotal = subtotal,
            AvailablePointsBalance = user.PointsBalance,
            MaxRedeemablePoints = maxPts,
            MaxPointsDiscountEgp = maxDiscount,
            EgpValuePerPoint = settings.EgpValuePerPoint,
            PointsCapPercent = settings.PointsCapPercent,
            Items = items,
            PickupSlotOptions = slotOptions,
            PickupCalendarDays = calendarDays
        };
    }

    private static List<PickupSlotOptionVM> BuildPickupSlotOptions(ChefProfile chef) =>
        ChefAvailabilityHelper.BuildScheduledSlots(chef)
            .Select(s => new PickupSlotOptionVM
            {
                Value = s.Value,
                Label = s.Label,
                DayGroup = s.DayGroup
            })
            .ToList();

    private static List<PickupDayCalendarVM> BuildPickupCalendarDays(ChefProfile chef) =>
        ChefAvailabilityHelper.BuildPickupCalendarDays(chef)
            .Select(d => new PickupDayCalendarVM
            {
                DateKey = d.DateKey,
                WeekdayShort = d.WeekdayShort,
                WeekdayFull = d.WeekdayFull,
                DayNumber = d.DayNumber,
                MonthShort = d.MonthShort,
                RelativeLabel = d.RelativeLabel,
                BusinessHoursLabel = d.BusinessHoursLabel,
                IsOpenDay = d.IsOpenDay,
                Slots = d.Slots.Select(s => new PickupSlotOptionVM
                {
                    Value = s.Value,
                    Label = s.Label,
                    DayGroup = s.DayGroup
                }).ToList()
            })
            .ToList();
}
