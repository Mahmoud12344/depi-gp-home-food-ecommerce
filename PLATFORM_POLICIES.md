# HomeChef Platform Policies & Configuration Reference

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
- **Idempotent Checkout:** `SubmissionToken` prevents duplicate order creation on double-submit (`CheckoutController`).
- **Where to change:** `depiR5gp/Controllers/CartController.cs`, `depiR5gp/Controllers/CheckoutController.cs`.

### 2.2 Payments & Order Activation
- **Cash on Pickup:** Enters `Pending` immediately and clears the cart.
- **Card (Stripe Checkout):** Creates an order in `PendingPayment` and redirects to Stripe Checkout. Promotes to `Pending` (clearing the cart) when `/stripe/webhook` receives `checkout.session.completed` or `OrdersController.TrySyncStripePaymentAsync` verifies payment. Expired sessions (`checkout.session.expired`) mark `PendingPayment` orders `Cancelled`.
- **Where to change:** `depiR5gp/Controllers/CheckoutController.cs`, `depiR5gp/Controllers/StripeWebhookController.cs`, `depiR5gp/Controllers/OrdersController.cs`.

### 2.3 Cancellations & Card Refund Policy
- **Allowed Window:** Customers may cancel an order **only while it is `Pending` or `Accepted`** (`OrdersController.Cancel`). Once the chef moves an order to `Preparing`, cancellation is locked.
- **Cash Orders:** Cancelled Cash orders void payment (`PaymentVoided`).
- **Card Orders (Admin Refund Gate):** Cancelled or Chef/Admin-rejected Card orders automatically create a **`RefundRequest` (`Requested`)** in the Admin queue (`AdminController.Refunds` → `AdminService.ApproveRefundAsync` / `RejectRefundAsync`). Approved refunds execute a full Stripe Refund and update `PaymentStatus = Refunded`.
- **Where to change:** `depiR5gp/Controllers/OrdersController.cs`, `depiR5gp/Services/Implementations/AdminServic.cs`.

### 2.4 Loyalty Points Policy
- **Redemption:** Up to `PointsCapPercent` (`50%`) of order total at checkout, valued at `EgpValuePerPoint` (`0.20 EGP/pt`).
- **Earning:** Earned at `1 pt / EgpPerPointEarned` (`10 EGP`) on the final paid total — awarded on **Card payment confirmation** or **Cash order `Completed`**.
- **Refund Reversal:** Approving a Card refund revokes any unearned points from that order and returns redeemed points to the customer via `PointsLedger`.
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
- **Weekly Schedule + Manual Override:** Chefs configure 7-day hours in `/Chefs/EditProfile` and toggle `ManualAvailabilityOverride` in `/ChefDashboard/ToggleAvailability`.
- **Checkout Enforcement:** **ASAP** orders require the kitchen to be open right now (`IsOpenNow`); **Scheduled** orders require a future slot within the chef's configured working hours (`ChefAvailabilityHelper`).
- **Where to change:** **Per-Chef UI:** `/Chefs/EditProfile` & `/ChefDashboard` · **Code:** `depiR5gp/Models/Chefs/ChefAvailabilityHelper.cs`.

### 3.3 Order Acceptance & Fulfillment Approvals (Chef Required)
- **Order Acceptance Gate:** Incoming `Pending` orders require explicit Chef action in `/ChefDashboard/Orders`:
  - **Accept (`Pending → Accepted`)** or **Start Cooking (`Preparing`)** → **Ready (`Ready`)**.
  - **Reject (`Pending` or `Accepted` → `Rejected`)** via `ChefDashboardController.RejectOrder` (Cash voids payment; Card queues a `RefundRequest` for Admin).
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
| **Card Refunds** | Approve / Reject (`Admin/Refunds`) | Approval issues Stripe Refund, sets `PaymentStatus = Refunded`, revokes unearned points & returns redeemed points | `depiR5gp/Services/Implementations/AdminServic.cs`, `LoyaltyPointsService.cs` |
| **Chef Payouts** | Approve / Reject (`Admin/Payouts`) | Approval executes Stripe Connect transfer; rejection frees reserved `Pending` balance | `depiR5gp/Services/Implementations/AdminServic.cs`, `StripePaymentService.cs` |
| **Chef Suspension** | Suspend / Reactivate (`Admin/Users` / `Admin/Chefs`) | Auto-rejects `Pending`/`Accepted` orders (+ queues Card refunds). If `Preparing`/`Ready` orders exist, sets `SuspensionPending` and completes full lock automatically once active orders finish | `depiR5gp/Services/Implementations/UserManagementService.cs` |
| **Review Moderation** | Approve / Reject (`Admin/Reviews`) | Controls public visibility of customer reviews on Home & Chef profiles | `depiR5gp/Controllers/AdminController.cs` |
| **Platform Settings** | Update (`Admin/Settings`) | Updates global `CommissionRate` and Loyalty Points rates immediately | `depiR5gp/Controllers/AdminController.cs` |
