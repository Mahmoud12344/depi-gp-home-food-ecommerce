<!-- readme-gen:start:hero -->
<div align="center">
  <img src="https://capsule-render.vercel.app/api?type=waving&amp;color=0:572916,55:993F21,100:C35426&amp;height=140&amp;text=SofraDayma&amp;fontSize=56&amp;fontAlignY=29&amp;fontColor=ffffff" alt="SofraDayma" width="100%" />
  <p><strong>A pickup marketplace for home chefs and their neighbors.</strong></p>
</div>
<!-- readme-gen:end:hero -->

<!-- readme-gen:start:badges -->
<p align="center">
  <a href="depiR5gp/depiR5gp.csproj"><img src="https://img.shields.io/badge/ASP.NET%20Core-10-512BD4?style=for-the-badge&amp;logo=dotnet&amp;logoColor=white" alt="ASP.NET Core 10" height="24" /></a>
  <a href="depiR5gp/Data/ApplicationDbContext.cs"><img src="https://img.shields.io/badge/SQL%20Server-EF%20Core-96372A?style=for-the-badge" alt="SQL Server with EF Core" height="24" /></a>
  <a href="depiR5gp/package.json"><img src="https://img.shields.io/badge/Tailwind%20CSS-4-036C85?style=for-the-badge&amp;logo=tailwindcss&amp;logoColor=white" alt="Tailwind CSS 4" height="24" /></a>
  <a href="#payments-and-payouts"><img src="https://img.shields.io/badge/Stripe-Connect-5146C5?style=for-the-badge&amp;logo=stripe&amp;logoColor=white" alt="Stripe Connect" height="24" /></a>
</p>
<!-- readme-gen:end:badges -->

<!-- readme-gen:start:intro -->
<p align="center">
  <a href="https://sufradayma-g0b2c3d3ehhgfrd9.uaenorth-01.azurewebsites.net/home/"><img src="https://img.shields.io/badge/Live%20Demo-Azure%20App%20Service-C35426?style=for-the-badge&amp;logo=microsoftazure&amp;logoColor=white" alt="Live demo on Azure App Service" height="32" /></a>
  <br />
  <a href="https://sufradayma-g0b2c3d3ehhgfrd9.uaenorth-01.azurewebsites.net/home/"><strong>↗ Launch SofraDayma</strong></a>
  <br />
  <sub>Hosted on Microsoft Azure · Proof-of-concept deployment</sub>
</p>

<p align="center">
  <a href="#product-tour">Product tour</a> ·
  <a href="#architecture">Architecture</a> ·
  <a href="#cicd-pipeline">CI/CD</a> ·
  <a href="#run-locally">Setup</a>
</p>

**SofraDayma** connects home chefs with customers across Cairo and Giza. Customers can reserve a tray of kunafa for the evening, message the chef and track their order until pickup. For card orders, Stripe places a hold at checkout and collects payment when the chef accepts.

> [!NOTE]
> The [live demo](https://sufradayma-g0b2c3d3ehhgfrd9.uaenorth-01.azurewebsites.net/home/) can load slowly. Its performance may differ from a production deployment.

<a href="depiR5gp/docs/imgs/hero.png"><img src="depiR5gp/docs/imgs/hero.png" width="100%" alt="SofraDayma homepage with a dish search box and links to browse food or meet the chefs" /></a>

<!-- readme-gen:end:intro -->

<!-- readme-gen:start:features -->
<img src="https://capsule-render.vercel.app/api?type=rect&amp;color=0:572916,55:993F21,100:C35426&amp;height=2" alt="" width="100%" />

## Product tour

<table>
  <tr>
    <td width="50%" valign="top">
      <strong>Choose a dish</strong><br />
      <a href="depiR5gp/docs/imgs/dishes_section.png"><img src="depiR5gp/docs/imgs/dishes_section.png" width="100%" alt="Customer catalog with food photos, prices and ratings" /></a><br />
      Browse dishes by kitchen and choose an available pickup time at checkout.
    </td>
    <td width="50%" valign="top">
      <strong>Follow the order</strong><br />
      <a href="depiR5gp/docs/imgs/customer_order_tracker.png"><img src="depiR5gp/docs/imgs/customer_order_tracker.png" width="100%" alt="Customer order timeline from placement through pickup" /></a><br />
      Track preparation, message the chef and confirm pickup when the food is ready.
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <strong>Run a kitchen</strong><br />
      <a href="depiR5gp/docs/imgs/chef_menue.png"><img src="depiR5gp/docs/imgs/chef_menue.png" width="100%" alt="Chef menu editor with prices, photos and availability switches" /></a><br />
      Chefs set prices, pause individual dishes and manage orders around their working hours.
    </td>
    <td width="50%" valign="top">
      <strong>Track sales</strong><br />
      <a href="depiR5gp/docs/imgs/Admin_dashboard.png"><img src="depiR5gp/docs/imgs/Admin_dashboard.png" width="100%" alt="Admin dashboard showing orders, commission and payment methods" /></a><br />
      Admins review kitchen applications, monitor sales and approve chef payouts.
    </td>
  </tr>
</table>

Select any screenshot to open it at full size.

<details>
<summary><img src="https://api.iconify.design/lucide/shopping-bag.svg?color=%23888888" width="16" height="16" alt="" /> <strong>Customers</strong> · Menu assistant, discovery and account · 7 screens</summary>

<table>
  <tr>
    <td colspan="2" valign="top">
      <strong>Menu assistant</strong><br />
      <a href="depiR5gp/docs/imgs/Ai_assistant_fullscreen.png"><img src="depiR5gp/docs/imgs/Ai_assistant_fullscreen.png" width="100%" alt="Assistant with suggested questions and recommended dishes" /></a>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <strong>Featured dishes</strong><br />
      <a href="depiR5gp/docs/imgs/home_dishes.png"><img src="depiR5gp/docs/imgs/home_dishes.png" width="100%" alt="Homepage carousel and featured dish" /></a>
    </td>
    <td width="50%" valign="top">
      <strong>List view</strong><br />
      <a href="depiR5gp/docs/imgs/vertical_dishes.png"><img src="depiR5gp/docs/imgs/vertical_dishes.png" width="100%" alt="Dish list with filters, prices and add-to-cart buttons" /></a>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <strong>Kitchen directory</strong><br />
      <a href="depiR5gp/docs/imgs/chefs_page.png"><img src="depiR5gp/docs/imgs/chefs_page.png" width="100%" alt="Chef profiles, ratings and kitchen links" /></a>
    </td>
    <td width="50%" valign="top">
      <strong>Sign in</strong><br />
      <a href="depiR5gp/docs/imgs/Login.png"><img src="depiR5gp/docs/imgs/Login.png" width="100%" alt="Email and password sign-in form" /></a>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <strong>Profile and address</strong><br />
      <a href="depiR5gp/docs/imgs/customer_portal.png"><img src="depiR5gp/docs/imgs/customer_portal.png" width="100%" alt="Customer profile and pickup area settings" /></a>
    </td>
    <td width="50%" valign="top">
      <strong>Messages</strong><br />
      <a href="depiR5gp/docs/imgs/customer_messages_portal.png"><img src="depiR5gp/docs/imgs/customer_messages_portal.png" width="100%" alt="Customer conversation with a kitchen" /></a>
    </td>
  </tr>
</table>

</details>

<details>
<summary><img src="https://api.iconify.design/lucide/chef-hat.svg?color=%23888888" width="16" height="16" alt="" /> <strong>Chefs</strong> · Orders, schedules and earnings · 6 screens</summary>

<table>
  <tr>
    <td width="50%" valign="top">
      <strong>Kitchen performance</strong><br />
      <a href="depiR5gp/docs/imgs/chaf_dashboard.png"><img src="depiR5gp/docs/imgs/chaf_dashboard.png" width="100%" alt="Chef dashboard with net earnings and orders by status" /></a>
    </td>
    <td width="50%" valign="top">
      <strong>Live orders</strong><br />
      <a href="depiR5gp/docs/imgs/chef_live_orders.png"><img src="depiR5gp/docs/imgs/chef_live_orders.png" width="100%" alt="Incoming orders with preparation status and kitchen actions" /></a>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <strong>Working hours</strong><br />
      <a href="depiR5gp/docs/imgs/chef_working_hours_controle.png"><img src="depiR5gp/docs/imgs/chef_working_hours_controle.png" width="100%" alt="Weekly opening and closing times for a kitchen" /></a>
    </td>
    <td width="50%" valign="top">
      <strong>Customer chat</strong><br />
      <a href="depiR5gp/docs/imgs/chef_chat_side.png"><img src="depiR5gp/docs/imgs/chef_chat_side.png" width="100%" alt="Chef inbox and conversation with a customer" /></a>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <strong>Order history</strong><br />
      <a href="depiR5gp/docs/imgs/chef_order_history.png"><img src="depiR5gp/docs/imgs/chef_order_history.png" width="100%" alt="Past orders with totals and completion status" /></a>
    </td>
    <td width="50%" valign="top">
      <strong>Wallet and payouts</strong><br />
      <a href="depiR5gp/docs/imgs/chef_wallets_payouts.png"><img src="depiR5gp/docs/imgs/chef_wallets_payouts.png" width="100%" alt="Available balance, commission owed and transaction history" /></a>
    </td>
  </tr>
</table>

</details>

<details>
<summary><img src="https://api.iconify.design/lucide/shield.svg?color=%23888888" width="16" height="16" alt="" /> <strong>Admins</strong> · Balances, approvals and moderation · 3 screens</summary>

<table>
  <tr>
    <td colspan="2" valign="top">
      <strong>Chef balances and payouts</strong><br />
      <a href="depiR5gp/docs/imgs/admin_chash_payouts.png"><img src="depiR5gp/docs/imgs/admin_chash_payouts.png" width="100%" alt="Chef earnings, cash commission offsets and payout requests" /></a>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <strong>Kitchen applications</strong><br />
      <a href="depiR5gp/docs/imgs/admin_chef_applications.png"><img src="depiR5gp/docs/imgs/admin_chef_applications.png" width="100%" alt="Chef verification queue with pending applications" /></a>
    </td>
    <td width="50%" valign="top">
      <strong>Chat monitoring</strong><br />
      <a href="depiR5gp/docs/imgs/admin_chat_monotring.png"><img src="depiR5gp/docs/imgs/admin_chat_monotring.png" width="100%" alt="Admin conversation filters and monitoring list" /></a>
    </td>
  </tr>
</table>

</details>
<!-- readme-gen:end:features -->

<!-- readme-gen:start:my-role -->
<img src="https://capsule-render.vercel.app/api?type=rect&amp;color=0:572916,55:993F21,100:C35426&amp;height=2" alt="" width="100%" />

## My role & contributions

### Team Leader · Scrum Master · Full-Stack .NET Developer

I led our six-person team and focused on orders, payments, admin tools and Azure deployment.

#### Leadership & project management

- Planned and ran sprints.
- Reviewed and refined epics and user stories with the team.
- Coordinated work across feature branches.
- Reviewed pull requests and merged changes into `main`.

#### Technical contributions

| Area                     | Contributions                                                                                                                                                                                                                    | References                                                                                                                                                             |
| ------------------------ | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Project setup & CI/CD    | Set up the solution and development environment and wrote the GitHub Actions workflow that deploys to Azure App Service.                                                                                                         | [deploy.yml](.github/workflows/deploy.yml)                                                                                                                             |
| Azure deployment         | Moved uploads and Data Protection keys to persistent storage on Azure App Service.                                                                                                                                               | [StorageOptions.cs](depiR5gp/Options/StorageOptions.cs)                                                                                                                |
| Orders & Stripe payments | Built the order lifecycle, single-kitchen cart, Stripe Checkout, cancellations and the admin refund queue. Added a 14-day pre-order window and card capture on chef acceptance.                                                  | [#24](https://github.com/Mahmoud12344/depi-gp-home-food-ecommerce/pull/24), [#36](https://github.com/Mahmoud12344/depi-gp-home-food-ecommerce/pull/36)                 |
| Chef payouts & finance   | Implemented chef balances, Stripe Connect payouts, the commission rate, admin settlements, cash reconciliation and loyalty points.                                                                                               | [ChefBalanceService.cs](depiR5gp/Services/Implementations/ChefBalanceService.cs), [LoyaltyPointsService.cs](depiR5gp/Services/Implementations/LoyaltyPointsService.cs) |
| Admin moderation         | Built customer and chef account management, chef suspension that waits for active orders to finish, review moderation and commission agreement validation.                                                                       | [#9](https://github.com/Mahmoud12344/depi-gp-home-food-ecommerce/pull/9), [#16](https://github.com/Mahmoud12344/depi-gp-home-food-ecommerce/pull/16)                   |
| Kitchen availability     | Added working hours, a manual availability override and automatic opening on approval.                                                                                                                                           | [ChefAvailabilityHelper.cs](depiR5gp/Models/Chefs/ChefAvailabilityHelper.cs)                                                                                           |
| Seeding & data safety    | Separated core seeders from demo seeders and made demo data opt-in for production.                                                                                                                                               | [#14](https://github.com/Mahmoud12344/depi-gp-home-food-ecommerce/pull/14)                                                                                             |
| Security & refactoring   | Hardened authentication and file handling, and moved file uploads into a service layer.                                                                                                                                          | [LocalFileService.cs](depiR5gp/Services/Implementations/LocalFileService.cs)                                                                                           |

<!-- readme-gen:end:my-role -->

<!-- readme-gen:start:tech-stack -->
<img src="https://capsule-render.vercel.app/api?type=rect&amp;color=0:572916,55:993F21,100:C35426&amp;height=2" alt="" width="100%" />

## Architecture

<p align="center">
  <img src="https://skillicons.dev/icons?i=cs,dotnet,js,tailwind,azure,githubactions&amp;theme=dark" alt="C#, .NET, JavaScript, Tailwind CSS, Azure and GitHub Actions" height="40" />
</p>

One [ASP.NET Core MVC application](depiR5gp/Program.cs) serves the storefront, chef workspace and admin portal. ASP.NET Core Identity controls access by role. Razor, Tailwind CSS and Alpine.js power the interface, and Entity Framework Core stores orders, payments and messages in SQL Server.

<!-- readme-gen:end:tech-stack -->

<!-- readme-gen:start:architecture -->

[![The three portals share MVC services, Identity, SQL Server and SignalR, with file storage, Stripe and optional Gemini integrations](docs/diagrams/platform.svg)](docs/diagrams/platform.svg)

| What happens if…                    | How the app handles it                                                                                                                                                                                                                               |
| ----------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| A customer submits checkout twice?  | [Checkout](depiR5gp/Controllers/CheckoutController.cs#L58-L70) checks the submission token against that customer’s orders and redirects repeat submissions to the existing confirmation.                                                             |
| The kitchen closes before checkout? | The server [checks availability again](depiR5gp/Controllers/CheckoutController.cs#L86-L115). A customer can schedule a later pickup during [kitchen hours](depiR5gp/Models/Chefs/ChefAvailabilityHelper.cs) unless the chef has paused orders.       |
| A chat connection drops?            | The [chat service](depiR5gp/Services/Implementations/ChatService.cs#L141-L189) saves messages before SignalR delivers them. On reconnect, the [browser](depiR5gp/wwwroot/js/chat.js#L301-L339) rejoins the conversation and fetches missed messages. |
| Gemini is unavailable?              | The [menu assistant](depiR5gp/Services/Implementations/AiAssistantService.cs#L261-L306) searches the local catalog. This also works without an API key.                                                                                              |

[Explore all four diagrams](docs/diagrams/overview.md) · [Read the platform policies](PLATFORM_POLICIES.md)

### From checkout to pickup

Each cart belongs to one kitchen. Cash orders go straight to the chef. Card orders wait for Stripe to confirm the authorization. If [capturing the hold](depiR5gp/Controllers/ChefDashboardController.cs#L284-L334) fails when the chef accepts, the order stays pending.

<details open>
<summary><img src="https://api.iconify.design/lucide/refresh-cw.svg?color=%23888888" width="16" height="16" alt="" /> <strong>Order lifecycle diagram</strong> · Cash, card, cancellation and pickup</summary>

[![Cash and card orders converge at Pending and progress through Accepted, Preparing and Ready to Completed, with expiry, rejection and cancellation paths](docs/diagrams/order-lifecycle.svg)](docs/diagrams/order-lifecycle.svg)

The customer can [cancel](depiR5gp/Controllers/OrdersController.cs#L157-L309) and the chef can reject the order until preparation starts. Once the order is ready, the customer confirms pickup. The chef can also mark it complete after six hours in `Ready`.

</details>

### Payments and payouts

A chef keeps the cash collected at pickup, so the platform deducts the commission on those orders from card earnings. The [balance calculation](depiR5gp/Services/Implementations/ChefBalanceService.cs#L23-L56) also subtracts pending and completed payouts. An admin approves each transfer through Stripe Connect.

<details open>
<summary><img src="https://api.iconify.design/lucide/wallet.svg?color=%23888888" width="16" height="16" alt="" /> <strong>Financial ledger diagram</strong> · Refunds, loyalty points and chef balances</summary>

[![How card and cash payments, cancellations and refunds affect loyalty points and the balance available for a chef payout](docs/diagrams/financial-ledger.svg)](docs/diagrams/financial-ledger.svg)

The [webhook handler](depiR5gp/Controllers/StripeWebhookController.cs#L35-L68) checks Stripe’s signature and skips event IDs already in the order history. A cancellation releases the card hold or refunds a captured payment. Failed attempts go to admin review. A successful refund reverses [earned points](depiR5gp/Services/Implementations/LoyaltyPointsService.cs) and restores points the customer spent.

</details>
<!-- readme-gen:end:architecture -->

<!-- readme-gen:start:deployment -->

## CI/CD pipeline

<a href="https://github.com/Mahmoud12344/depi-gp-home-food-ecommerce/actions/workflows/deploy.yml"><img src="https://img.shields.io/github/actions/workflow/status/Mahmoud12344/depi-gp-home-food-ecommerce/deploy.yml?branch=deploy&amp;style=for-the-badge&amp;logo=githubactions&amp;logoColor=white&amp;label=Azure%20deploy" alt="Azure deployment status for the deploy branch" /></a>

Only a push to `deploy` starts the [GitHub Actions workflow](.github/workflows/deploy.yml). One Ubuntu job uses Node.js 22 to compile Tailwind, then restores and publishes the .NET 10 app in Release mode. The published package includes `wwwroot/css/site.css`.

[![A reviewed feature merges into main. Fast-forwarding deploy triggers the Tailwind build, .NET publish and deployment to Azure App Service.](docs/diagrams/ci-cd.svg)](docs/diagrams/ci-cd.svg)

The workflow deploys `./publish_output` to the Azure App Service named `SufraDayma` using the `AZURE_WEBAPP_PUBLISH_PROFILE` GitHub secret. It has no automated test step. The [pickup walkthrough](#try-a-pickup-order) covers the main order flow for manual testing.

<!-- readme-gen:end:deployment -->

<!-- readme-gen:start:quick-start -->
<img src="https://capsule-render.vercel.app/api?type=rect&amp;color=0:572916,55:993F21,100:C35426&amp;height=2" alt="" width="100%" />

## Run locally

Use the **.NET 10 SDK**, **Node.js 22 with npm** and **SQL Server**. Start with a fresh development database and a login that can apply migrations. The [demo seeder](depiR5gp/Data/Seeding/Seeders/DemoDishesSeeder.cs#L182-L239) can remove or archive dishes outside its sample menu.

### 1. Install dependencies and build the stylesheet

```bash
git clone https://github.com/Mahmoud12344/depi-gp-home-food-ecommerce.git
cd depi-gp-home-food-ecommerce/depiR5gp
dotnet restore
npm ci
npm run css:build
```

### 2. Configure local secrets

Replace the placeholders before running these commands in the web project directory. The [payment service](depiR5gp/Services/Implementations/StripePaymentService.cs#L20-L46) reads the Stripe key and webhook signing secret even when a customer chooses cash.

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "<local SQL Server connection string>"
dotnet user-secrets set "Seeding:DefaultPassword" "<new local demo password>"
dotnet user-secrets set "Stripe:SecretKey" "<Stripe test secret key>"
dotnet user-secrets set "Stripe:WebhookSecret" "<webhook signing secret>"
dotnet user-secrets set "App:BaseUrl" "https://localhost:7101"
```

Before the first launch, choose a demo password of at least six characters with uppercase and lowercase letters, a digit and a symbol. Changing the setting later leaves existing accounts unchanged.

### 3. Start the app

```bash
dotnet dev-certs https --trust
dotnet run --launch-profile https
```

Open **https://localhost:7101**. On startup, the app [applies migrations and seeds data](depiR5gp/Program.cs#L258-L294). Check the logs for warnings if the catalog is empty or sign-in fails. The server can keep running after a database error.

<!-- readme-gen:end:quick-start -->

<!-- readme-gen:start:usage -->

### Try a pickup order

Use separate browser profiles for the customer and chef. These [development accounts](depiR5gp/Data/Seeding/Seeders/DemoUsersSeeder.cs) share the password you set above.

1. **Place an order** as `customer.sara@seed.homechef.test`. Find Layla’s [Pistachio & Ashta Kunafa Tray](depiR5gp/Data/Seeding/Seeders/DemoDishesSeeder.cs#L72-L76), choose a pickup slot and select **Cash on Pickup**.
2. **Prepare the order** as `chef.layla@seed.homechef.test`. Open live orders, accept Sara’s order, start preparation and mark it ready.
3. **Confirm pickup** in Sara’s order tracker. The status changes to **Completed**.
4. **Check the balance** as `admin@seed.homechef.test`. Open the payout dashboard to see how the cash commission affects Layla’s balance.
<!-- readme-gen:end:usage -->

<!-- readme-gen:start:dev-reference -->
<img src="https://capsule-render.vercel.app/api?type=rect&amp;color=0:572916,55:993F21,100:C35426&amp;height=2" alt="" width="100%" />

## Developer reference
<!-- readme-gen:end:dev-reference -->

<table>
<tr><td width="100%">
<!-- readme-gen:start:configuration -->
<details>
<summary><img src="https://api.iconify.design/lucide/settings.svg?color=%23888888" width="16" height="16" alt="" /> <strong>Development settings and integrations</strong></summary>

- **Live reload** works with `npm run dev` in a POSIX shell. On Windows, run `dotnet watch run --launch-profile https` and `npm run css:watch` in separate terminals.
- **Stripe test events** go to `POST https://localhost:7101/stripe/webhook`. Forward `checkout.session.completed`, `checkout.session.expired` and `payment_intent.canceled`. Use the listener’s signing secret for `Stripe:WebhookSecret`.
- **Menu recommendations** use Gemini when you set `AiAssistant:ApiKey`. Leave it unset for local menu search.
- **Demo data** loads by default in Development. Set `Seeding:EnableDemoData` to `false` to skip demo seeding on future runs.
- **File storage** uses [configurable paths](depiR5gp/Options/StorageOptions.cs) for uploads, chat attachments and Data Protection keys.

</details>
<!-- readme-gen:end:configuration -->
</td></tr>
<tr><td width="100%">
<!-- readme-gen:start:tree -->
<details>
<summary><img src="https://api.iconify.design/lucide/folder-tree.svg?color=%23888888" width="16" height="16" alt="" /> <strong>Source map</strong></summary>

```text
depiR5gp/
├── Program.cs       Application startup, routes and service registration
├── Controllers/     Storefront, checkout, dashboards and Stripe webhooks
├── Services/        Chat, recommendations, loyalty points and payments
├── Hubs/            SignalR chat connections
├── Models/          Domain entities and pickup rules
├── Repositories/    Data access and unit of work
├── Data/            EF Core context and seeders
├── Migrations/      SQL Server schema history
├── Views/           Razor views and shared layouts
└── wwwroot/         JavaScript, CSS and static assets
```

</details>
<!-- readme-gen:end:tree -->
</td></tr>
<tr><td width="100%">
<!-- readme-gen:start:health -->
<details open >
<summary><img src="https://api.iconify.design/lucide/clipboard-check.svg?color=%23888888" width="16" height="16" alt="" /> <strong>Project health and verification</strong></summary>

Each bar counts the listed checks that passed or are configured in the repository.

| Checks                                                          | Result                     |
| --------------------------------------------------------------- | -------------------------- |
| Tailwind compilation, .NET build and publish                    | `████████████████████` 3/3 |
| Push trigger, publish step and Azure deploy step                | `████████████████████` 3/3 |
| C# [nullable reference types](depiR5gp/depiR5gp.csproj) enabled | `████████████████████` 1/1 |
| Setup guide, platform policies and diagrams                     | `████████████████████` 3/3 |
| Automated test project and test step in CI                      | `░░░░░░░░░░░░░░░░░░░░` 0/2 |

To reproduce the build from `depiR5gp/`, run `npm ci`, `npm run css:build` and `dotnet publish -c Release`. Use the pickup walkthrough above to check the order flow manually.

</details>
<!-- readme-gen:end:health -->
</td></tr>
</table>

<!-- readme-gen:start:acknowledgments -->
<img src="https://capsule-render.vercel.app/api?type=rect&amp;color=0:572916,55:993F21,100:C35426&amp;height=2" alt="" width="100%" />

## Team & acknowledgments

SofraDayma was built by six of us as our graduation project for the Digital Egypt Pioneers Initiative (DEPI).

- **Mahmoud Mohsen** ([@Mahmoud12344](https://github.com/Mahmoud12344)) · team lead, orders, payments, admin tools and Azure deployment
- **Mariam Gamal** ([@MariamGamal11](https://github.com/MariamGamal11)) · authentication, the data layer, the Gemini menu assistant, the chef portal and much of the UI
- **Shehab Ahmed** ([@shehab4567ahmed-glitch](https://github.com/shehab4567ahmed-glitch)) · chef onboarding, application review and chef profiles
- **Mohamed Fathy** ([@MohamedFathy610](https://github.com/MohamedFathy610)) · real-time chat, support tickets, notifications, search and filters
- **Mohamed Sayed** ([@Mohamedsayed101](https://github.com/Mohamedsayed101)) · cart, favorites, order tracking and the customer profile
- **Hossam** ([@HossamIbrahim-55](https://github.com/HossamIbrahim-55)) · menu management

Thanks to everyone on the team for the long sprints, the patient code reviews and the merge conflicts we sorted out together. I learned a lot from working with each of you.

<!-- readme-gen:end:acknowledgments -->

<!-- readme-gen:start:footer -->
<div align="center">
  <strong>DEPI graduation project</strong> · <a href="https://github.com/Mahmoud12344/depi-gp-home-food-ecommerce/graphs/contributors">Meet the contributors</a>
  <img src="https://capsule-render.vercel.app/api?type=waving&amp;color=0:572916,55:993F21,100:C35426&amp;height=68&amp;section=footer" alt="" width="100%" />
</div>
<!-- readme-gen:end:footer -->
