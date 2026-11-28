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

        var vm = BuildCheckoutPageVM(cart, user);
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
        if (chef.Status != "Approved" || chef.User.Status != UserStatus.Active || !chef.IsAcceptingOrders)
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

        var validSlots = BuildPickupSlotOptions(chef.WorkingHours);
        string selectedSlot = string.IsNullOrWhiteSpace(model.PickupSlot) ? "ASAP" : model.PickupSlot.Trim();
        if (!validSlots.Any(s => string.Equals(s.Value, selectedSlot, StringComparison.Ordinal)))
        {
            selectedSlot = "ASAP";
        }

        if (!ModelState.IsValid)
        {
            var vm = BuildCheckoutPageVM(cart, user);
            vm.CustomerName = model.CustomerName;
            vm.CustomerPhone = model.CustomerPhone;
            vm.CustomerEmail = model.CustomerEmail;
            vm.PickupSlot = selectedSlot;
            vm.OrderNotes = model.OrderNotes;
            vm.PaymentMethod = isCard ? "card" : "cash";
            return View(vm);
        }

        // D13 / D13b: Snapshot current global commission rate from PlatformSettings
        decimal commissionRate = await context.PlatformSettings
            .AsNoTracking()
            .Select(s => (decimal?)s.CommissionRate)
            .FirstOrDefaultAsync() ?? 0.1500m;
        if (commissionRate > 1m) commissionRate = Math.Round(commissionRate / 100m, 4);

        decimal subtotal = cart.Items.Sum(i => i.Quantity * GetUnitPrice(i));
        decimal commissionAmount = Math.Round(subtotal * commissionRate, 2, MidpointRounding.AwayFromZero);
        decimal total = subtotal;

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
            PointsDiscount = 0.00m,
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
            order.AppendPaymentEvent("Pending", user.Id, "Awaiting Stripe Checkout payment");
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
                var retryVm = BuildCheckoutPageVM(cart, user);
                retryVm.CustomerName = model.CustomerName;
                retryVm.CustomerPhone = model.CustomerPhone;
                retryVm.CustomerEmail = model.CustomerEmail;
                retryVm.PickupSlot = selectedSlot;
                retryVm.OrderNotes = model.OrderNotes;
                retryVm.PaymentMethod = "card";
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

    private static CheckoutPageVM BuildCheckoutPageVM(Models.Cart.Cart cart, AppUser user)
    {
        var items = cart.Items.OrderBy(i => i.Id).Select(x => new CheckoutItemVM
        {
            DishId = x.DishId,
            DishName = x.Dish.Name,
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

        return new CheckoutPageVM
        {
            SubmissionToken = Guid.NewGuid().ToString("N"),
            ChefProfileId = cart.ChefProfileId,
            KitchenName = cart.ChefProfile.KitchenName,
            KitchenAddress = cart.ChefProfile.Address ?? PickupAreas.NameOf(cart.ChefProfile.Area),
            CustomerName = $"{user.FirstName} {user.LastName}".Trim(),
            CustomerPhone = user.PhoneNumber ?? string.Empty,
            CustomerEmail = user.Email ?? string.Empty,
            Subtotal = items.Sum(i => i.LineTotal),
            Items = items,
            PickupSlotOptions = BuildPickupSlotOptions(cart.ChefProfile.WorkingHours)
        };
    }

    private static List<PickupSlotOptionVM> BuildPickupSlotOptions(ICollection<ChefWorkingHours> workingHours)
    {
        var options = new List<PickupSlotOptionVM>
        {
            new() { Value = "ASAP", Label = "ASAP (Freshly prepared, ~45 mins)" }
        };

        if (workingHours.Count == 0)
        {
            return options;
        }

        var now = DateTime.Now;
        var hoursByDay = workingHours.ToDictionary(w => w.DayOfWeek);

        for (int dayOffset = 0; dayOffset < 7; dayOffset++)
        {
            var date = now.Date.AddDays(dayOffset);
            byte dow = (byte)date.DayOfWeek;
            if (!hoursByDay.TryGetValue(dow, out var schedule)) continue;

            var slotStart = date.Add(schedule.OpenTime.ToTimeSpan());
            var closeAt = date.Add(schedule.CloseTime.ToTimeSpan());

            while (slotStart.AddMinutes(30) <= closeAt)
            {
                if (slotStart > now.AddMinutes(45))
                {
                    var slotEnd = slotStart.AddMinutes(30);
                    string val = $"{slotStart:yyyy-MM-dd HH:mm} - {slotEnd:HH:mm}";
                    string label = $"{date.ToString("ddd, MMM d", CultureInfo.InvariantCulture)} · {slotStart.ToString("h:mm tt", CultureInfo.InvariantCulture)} – {slotEnd.ToString("h:mm tt", CultureInfo.InvariantCulture)}";
                    options.Add(new PickupSlotOptionVM { Value = val, Label = label });
                }
                slotStart = slotStart.AddMinutes(30);
            }
        }

        return options;
    }
}
