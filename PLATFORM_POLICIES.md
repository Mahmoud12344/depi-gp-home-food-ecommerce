# SofraDayma Platform Policies & Configuration Reference

> **Purpose:** Single canonical internal reference for all platform rules, approval gates, financial formulas, and **where to change** each policy.  
> **Public Mirror:** Served live to Customers, Chefs, and Admins at **`/Policies`** (`HomeController.Policies` → `depiR5gp/Views/Home/Policies.cshtml`), reading dynamic rates from `PlatformSettings` so public figures never drift.

---

## 1. Live-Configurable Settings (Admin UI)

Change these in **`/Admin/Settings`** (`AdminController.Settings`, persisted in `PlatformSettings`). Updates take effect immediately on new checkouts, loyalty calculations, and `/Policies`.

| Setting | Default | Description | Code / Model |
| :--- | :--- | :--- | :--- |
| **CommissionRate** | `0.1500m` (`15%`) | Platform fee snapshotted onto each `Order.CommissionRate` at checkout | `depiR5gp/Models/Platform/PlatformSettings.cs` |
| **PointsCapPercent** | `50` (`50%`) | Maximum % of order total a customer can pay using loyalty points | `depiR5gp/Models/Platform/PlatformSettings.cs` |
| **EgpPerPointEarned** | `10` (`1 pt / 10 EGP`) | Spend threshold per 1 loyalty point earned (based on cash/card paid total) | `depiR5gp/Models/Platform/PlatformSettings.cs` |
| **EgpValuePerPoint** | `0.20m` (`0.20 EGP / pt`) | Monetary discount value of 1 redeemed loyalty point | `depiR5gp/Models/Platform/PlatformSettings.cs` |
| **RefundWindowHours** | `24` (`24h`) | Reference refund review window stored in `PlatformSettings` | `depiR5gp/Models/Platform/PlatformSettings.cs` |

---

## 2. Customer Policies

### 2.1 Ordering & Pickup Model
- **Single-Chef Cart:** A customer cart holds items from **one kitchen at a time** (`CartController.Add`).
- **Pickup Only (EGP):** All orders are **direct kitchen pickup** in **EGP** (no platform delivery).
- **ASAP & 14-Day Scheduled Pre-Orders:** Customers can add dishes and schedule a working-hours pickup slot up to **14 days ahead** (`ChefAvailabilityHelper.DefaultMaxPreOrderDays = 14`, including overnight shifts where `CloseTime < OpenTime`) even while a kitchen is outside working hours. Explicit manual kitchen pause (`ManualAvailabilityOverride == false`) blocks both ASAP and new scheduled pre-orders.
- **Idempotent Checkout:** `SubmissionToken` prevents duplicate order creation on double-submit (`CheckoutController`).
- **Where to change:** `depiR5gp/Models/Chefs/ChefAvailabilityHelper.cs`, `depiR5gp/Controllers/CartController.cs`, `depiR5gp/Controllers/CheckoutController.cs`.

### 2.2 Payments & Order Activation
- **Cash on Pickup:** Enters `Pending` immediately and clears the cart.
- **Card Hold via Stripe Manual Capture (`capture_method = manual`):** Creates an order in `PendingPayment` and redirects to Stripe Checkout (`StripePaymentService.CreateCheckoutSessionAsync`). Upon card authorization (`PaymentIntent.Status == "requires_capture"`), `/stripe/webhook` (`checkout.session.completed`) or `OrdersController.TrySyncStripePaymentAsync` verifies the hold, promotes the order to `Pending` with `PaymentStatus = "Authorized"`, clears the cart, and notifies the chef.
- **Chef Capture on Accept & 7-Day Hold Window:** Funds stay held until the chef accepts (`Pending → Accepted`, within Stripe's 7-day authorization window). Accepting captures the `PaymentIntent` (`Paid`) and triggers earned loyalty points. If unaccepted after 7 days, Stripe fires `payment_intent.canceled` and the webhook marks the order `Expired` (`PaymentStatus = "Released"`) and restores redeemed points.
- **Abandoned Checkouts:** Expired sessions (`checkout.session.expired`) mark `PendingPayment` orders `Expired` and restore any redeemed loyalty points (`RestoreRedeemedPointsAsync`).
- **Where to change:** `depiR5gp/Services/Implementations/StripePaymentService.cs`, `depiR5gp/Controllers/CheckoutController.cs`, `depiR5gp/Controllers/StripeWebhookController.cs`, `depiR5gp/Controllers/OrdersController.cs`.

### 2.3 Cancellations & Auto-Release / Card Refund Policy
- **Allowed Window:** Customers may cancel an order **only while it is `Pending` or `Accepted`** (`OrdersController.Cancel`). Once the chef moves an order to `Preparing`, cancellation is locked.
- **Cash Orders:** Cancelled or rejected Cash orders void payment (`PaymentVoided`) and return redeemed points (`RestoreRedeemedPointsAsync`).
- **Held Card Orders (`PaymentStatus = Authorized`):** Customer cancellation or Chef rejection immediately calls `StripePaymentService.CancelPaymentIntentAsync`, transitioning payment to `Released` (`0` fees), logging an audit `RefundRequest` (`Status = Approved`, `Decision = AutoReleased`), and restoring redeemed points.
- **Captured Card Orders (`PaymentStatus = Paid`, before `Preparing`):** Customer cancellation or Chef rejection immediately calls `StripePaymentService.CreateRefundAsync`, transitioning payment to `Refunded` (`Decision = AutoApproved`) and running `HandleApprovedCardRefundAsync`.
- **Admin Queue Fallback:** Orders only enter `RefundQueued` (`Status = Requested` in `/Admin/Refunds`) if Stripe rejects/fails a real-time release/refund or on admin-triggered suspension/disputes (`AdminController.Refunds` → `AdminService.ApproveRefundAsync` / `RejectRefundAsync`).
- **Where to change:** `depiR5gp/Controllers/OrdersController.cs`, `depiR5gp/Controllers/ChefDashboardController.cs`, `depiR5gp/Services/Implementations/AdminServic.cs`.

### 2.4 Loyalty Points Policy
- **Redemption:** Up to `PointsCapPercent` (`50%`) of order total at checkout, valued at `EgpValuePerPoint` (`0.20 EGP/pt`).
- **Earning:** Earned at `1 pt / EgpPerPointEarned` (`10 EGP`) on the final paid total — awarded on **Card payment capture (Chef Accept)** or **Cash order `Completed`**.
- **Release, Expiration & Refund Reversal:** `RestoreRedeemedPointsAsync` returns redeemed points on held Card/Cash/expired cancellations; `HandleApprovedCardRefundAsync` revokes earned points and returns redeemed points on captured Card refunds.
- **Where to change:** `Admin/Settings` (rates) and `depiR5gp/Services/Implementations/LoyaltyPointsService.cs` (rules).

### 2.5 Verified Review Policy
- **Eligibility:** Only customers with a **`Completed`** order from a kitchen may submit or edit a review (`ReviewsController.Create` / `Edit`).
- **Moderation:** Admin can review and moderate published reviews (`AdminController.Reviews`).
- **Where to change:** `depiR5gp/Controllers/ReviewsController.cs`, `depiR5gp/Controllers/AdminController.cs`.

---

## 3. Home Chef Policies & Required Approvals

### 3.1 Kitchen Onboarding & Admin Approval
- **Required Submission:** Chefs must submit kitchen details plus **valid Government ID** and **food hygiene certification** documents via `/Chefs/Onboarding`.
- **Admin Gate:** New applications stay `Pending` until an Admin approves or rejects them (`AdminController.Chefs` → `AdminService.ApproveApplicationAsync`). Approval unlocks `/ChefDashboard` and automatically sets `IsAcceptingOrders = true`.
- **Where to change:** `depiR5gp/Controllers/ChefsController.cs`, `depiR5gp/Services/Implementations/AdminServic.cs`.

### 3.2 Working Hours & Availability Control
- **Timezone:** All schedules are evaluated in **Cairo time** (`Africa/Cairo` / `Egypt Standard Time`).
- **Weekly Schedule + Manual Override:** Chefs configure 7-day hours (including overnight shifts) in `/Chefs/EditProfile` and toggle `ManualAvailabilityOverride` in `/ChefDashboard/ToggleAvailability`.
- **ASAP vs. Pre-Order Enforcement:** **ASAP** requires the kitchen to be open right now (`IsOpenForAsap`); **Scheduled** pre-orders allow customers to add items off-hours and pick any working-hours slot up to **14 days ahead** (`ChefAvailabilityHelper.BuildScheduledSlots`), unless manually paused (`ManualAvailabilityOverride == false`).
- **Where to change:** **Per-Chef UI:** `/Chefs/EditProfile` & `/ChefDashboard` · **Code:** `depiR5gp/Models/Chefs/ChefAvailabilityHelper.cs`.

### 3.3 Order Acceptance, Payment Capture & Fulfillment Approvals (Chef Required)
- **Accept & Capture Gate:** Incoming `Pending` Card orders hold funds in `Authorized` for Stripe's **7-day hold window**. Clicking **Accept (`Pending → Accepted`)** immediately captures the `PaymentIntent` (`Paid`) before confirming the order (`ChefDashboardController.UpdateOrderStatus`).
- **Rejection Before Cooking (`Pending` or `Accepted` → `Rejected`):** `ChefDashboardController.RejectOrder` immediately releases held authorizations (`CancelPaymentIntentAsync` → `Released`) or refunds captured Card payments (`CreateRefundAsync` → `Refunded`), falling back to `RefundQueued` only on transient Stripe errors (Cash voids payment).
- **Pickup Completion / 6h Force-Complete:** Customers confirm pickup (`OrdersController.ConfirmPickup`), or the Chef may **`ForceComplete`** a `Ready` order after **6+ hours** (`ChefDashboardController.ForceComplete`).
- **Where to change:** `depiR5gp/Controllers/ChefDashboardController.cs`.

### 3.4 Commission, Shared Balance & Payout Approval
- **Shared Balance Formula (`ChefBalanceService`):**  
  `WithdrawableBalance = max(0, CardEarningsNet - CashCommissionOwed - CommittedPayouts)`  
  where `CardEarningsNet` sums paid/non-refunded Card earnings after `Order.CommissionRate`, `CashCommissionOwed` sums platform commission owed on `Completed` Cash orders, and `CommittedPayouts` sums `Pending` + `Paid` payouts. Excess Cash commission records `DebtCarriedForward`.
- **Stripe Connect Requirement:** Chefs must complete **Stripe Connect Express v2** onboarding (`/ChefDashboard/ConnectStripe` via `/v2/core/accounts` & `account_links`) before requesting payouts.
- **Payout Request & Admin Gate:** Maximum **1 `Pending` payout** at a time (`ChefDashboardController.RequestPayout`). Every payout requires **Admin approval** (`Admin/Payouts`).
- **Where to change:** **Commission Rate:** `/Admin/Settings` · **Formula & Stripe Connect:** `depiR5gp/Services/Implementations/ChefBalanceService.cs`, `depiR5gp/Services/Implementations/StripePaymentService.cs`.

---

## 4. Admin Governance, Approvals & Moderation

| Workflow | Admin Action | System & User Impact | Code Location |
| :--- | :--- | :--- | :--- |
| **Chef Onboarding** | Approve / Reject (`Admin/Chefs`) | Approval activates `/ChefDashboard` and sets `IsAcceptingOrders = true`; rejection blocks kitchen listing | `depiR5gp/Services/Implementations/AdminServic.cs` |
| **Card Refunds & Auto-Releases** | Audit / Fallback Review (`Admin/Refunds`) | Pre-cooking cancellations & rejections auto-release holds (`AutoReleased`) or auto-refund (`AutoApproved`) via Stripe; Admin queue processes transient Stripe fallback requests & disputes, reversing unearned/redeemed points | `OrdersController.cs`, `ChefDashboardController.cs`, `AdminServic.cs`, `LoyaltyPointsService.cs` |
| **Chef Payouts** | Approve / Reject (`Admin/Payouts`) | Approval executes Stripe Connect transfer; rejection frees reserved `Pending` balance | `depiR5gp/Services/Implementations/AdminServic.cs`, `StripePaymentService.cs` |
| **Chef Suspension** | Suspend / Reactivate (`Admin/Users` / `Admin/Chefs`) | Auto-rejects `Pending`/`Accepted` orders (+ queues Card refunds). If `Preparing`/`Ready` orders exist, sets `SuspensionPending` and completes full lock automatically once active orders finish | `depiR5gp/Services/Implementations/UserManagementService.cs` |
| **Review Moderation** | Approve / Reject (`Admin/Reviews`) | Controls public visibility of customer reviews on Home & Chef profiles | `depiR5gp/Controllers/AdminController.cs` |
| **Platform Settings** | Update (`Admin/Settings`) | Updates global `CommissionRate` and Loyalty Points rates immediately | `depiR5gp/Controllers/AdminController.cs` |
