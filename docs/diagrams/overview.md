# SofraDayma diagrams

## Platform architecture

Customers, chefs and staff use one ASP.NET Core 10 MVC application. Guests can browse dishes. Checkout requires a customer account and a cart from one kitchen.

[![SofraDayma web portals, Identity, SignalR and MVC services connected to SQL Server, file storage, Stripe and optional Gemini](platform.svg)](platform.svg)

The app saves chat messages to SQL Server before SignalR delivers them. Attachments arrive over HTTP and go to file storage. The menu assistant can search the local menu when Gemini is unavailable or no API key is configured.

## From checkout to pickup

Cash orders go straight to **Pending**. A card order waits in **PendingPayment** until a Stripe webhook or an order page verifies a hold or payment. If the chef accepts a held order, the app must capture the payment before the order can advance.

[![Cash and card orders progress through Pending, Accepted, Preparing and Ready to Completed, with separate expiry, cancellation and rejection paths](order-lifecycle.svg)](order-lifecycle.svg)

Customers can cancel and chefs can reject while an order is **Pending** or **Accepted**. Once it reaches **Ready**, the customer can confirm pickup. The chef can also complete the order after six hours in **Ready**.

## Payments, points and payouts

When a customer cancels or a chef rejects an order, the app voids cash payments. For cards, it asks Stripe to release the hold or refund the captured charge. Failed attempts go to admin review. Suspending a kitchen also queues refunds for its paid card orders that were still **Pending** or **Accepted**.

[![How payment and refund events update loyalty points, and how completed orders and previous payouts determine the amount available for a Stripe Connect transfer](financial-ledger.svg)](financial-ledger.svg)

**Loyalty points** accrue when the app records a card payment or completes a cash order. A successful refund reverses earned points and returns redeemed points. If the checkout session expires or Stripe cancels a pending hold, the order becomes **Expired** and the customer gets their redeemed points back.

**Chef balance** starts with net card earnings from completed orders. The app deducts commission owed on completed cash orders and all pending or completed payouts. A chef with a positive balance and no pending request can request a payout. An admin approves the transfer to the chef’s connected Stripe account.

## CI/CD pipeline

The team merges reviewed feature pull requests into `main` and fast-forwards `deploy` for a release. **Only a push to `deploy`** starts the [GitHub Actions workflow](../../.github/workflows/deploy.yml).

[![Feature pull requests merge into main. A push to deploy starts GitHub Actions, which builds Tailwind CSS and publishes the .NET app to Azure only if the build succeeds.](ci-cd.svg)](ci-cd.svg)

One Ubuntu job sets up Node.js 22 and .NET 10, compiles `site.css`, restores NuGet packages and publishes a Release build. The Azure action deploys `./publish_output` to the web app named `SufraDayma` using a publish profile stored in GitHub Secrets. The workflow has no automated test step.
