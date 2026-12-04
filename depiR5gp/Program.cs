using System.Threading.RateLimiting;
using depiR5gp.Data;
using depiR5gp.Data.Seeding;
using depiR5gp.Models.Users;
using depiR5gp.Options;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using depiR5gp.Services;
using depiR5gp.Services.Implementation;
using depiR5gp.Services.Implementations;
using depiR5gp.Services.Interfaces;
using depiR5gp.Hubs;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);

// Explicitly ensure User Secrets are loaded in local environments (even if ASPNETCORE_ENVIRONMENT is not Development),
// while Azure App Service overrides them via Environment Variables (Stripe__SecretKey, Stripe__WebhookSecret, App__BaseUrl).
builder.Configuration.AddUserSecrets<Program>(optional: true);

// Configure ForwardedHeaders for Azure App Service / reverse proxy HTTPS termination
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// Stripe & App:BaseUrl portable configuration (reads from user-secrets locally or Azure App Service environment variables)
builder.Services.AddOptions<StripeOptions>()
    .Bind(builder.Configuration.GetSection(StripeOptions.SectionName))
    .ValidateDataAnnotations();

builder.Services.AddOptions<AppUrlOptions>()
    .Bind(builder.Configuration.GetSection(AppUrlOptions.SectionName))
    .ValidateDataAnnotations();

builder.Services.AddOptions<AiAssistantOptions>()
    .Bind(builder.Configuration.GetSection(AiAssistantOptions.SectionName));
builder.Services.AddHttpClient("GeminiAi", client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
});
builder.Services.AddScoped<IAiAssistantService, AiAssistantService>();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, token) =>
    {
        context.HttpContext.Response.ContentType = "application/json";
        var isGuest = context.HttpContext.User.Identity?.IsAuthenticated != true;
        var msg = isGuest
            ? "You've reached the guest AI Assistant limit (10 requests/hour). Sign in for up to 30 requests/day or try again shortly."
            : "You're sending messages too quickly. Please wait a moment and try again.";

        await context.HttpContext.Response.WriteAsJsonAsync(new
        {
            success = false,
            errorMessage = msg
        }, token);
    };

    options.AddPolicy("AiAssistantPolicy", httpContext =>
    {
        if (httpContext.User.Identity?.IsAuthenticated == true)
        {
            var userKey = "user:" + (httpContext.User.Identity.Name ?? "auth");
            return RateLimitPartition.GetFixedWindowLimiter(userKey, _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 20,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
        }

        var ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter("guest:" + ip, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromHours(1),
            QueueLimit = 0
        });
    });
});

builder.Services.AddScoped<IStripePaymentService, StripePaymentService>();

// 1. Cross-platform DB Configuration (Windows / Linux Docker / Azure)
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);

var baseConnection = builder.Configuration.GetConnectionString("DefaultConnection") 
                     ?? "Server=.;Database=depiR5gp;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True";

var connectionBuilder = new SqlConnectionStringBuilder(baseConnection);
var dbServer = builder.Configuration["DbServer"];
var dbUser = builder.Configuration["DbUser"];
var dbPassword = builder.Configuration["DbPassword"];

if (!string.IsNullOrEmpty(dbServer))
{
    connectionBuilder.IntegratedSecurity = false;
    connectionBuilder.DataSource = dbServer;
    connectionBuilder.UserID = dbUser;
    connectionBuilder.Password = dbPassword;
    connectionBuilder.Encrypt = false;
    connectionBuilder.TrustServerCertificate = true;
}

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionBuilder.ConnectionString, sql =>
        sql.EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: TimeSpan.FromSeconds(10), errorNumbersToAdd: null)));

builder.Services.AddIdentity<AppUser, IdentityRole<int>>(options =>
{
    options.User.RequireUniqueEmail = true;
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
});

// Validate the auth cookie's security stamp on every request so that suspending/deactivating
// an account (which rotates the stamp) revokes the user's active sessions immediately.
builder.Services.Configure<SecurityStampValidatorOptions>(options =>
    options.ValidationInterval = TimeSpan.Zero);

builder.Services.AddMemoryCache();
builder.Services.AddScoped<IUserManagementService, UserManagementService>();
builder.Services.AddScoped<ILoyaltyPointsService, LoyaltyPointsService>();
builder.Services.AddScoped<IChefBalanceService, ChefBalanceService>();
builder.Services.AddScoped<IAdminDashboardService, AdminDashboardService>();
// Register Repositories & Unit of Work
builder.Services.AddScoped(typeof(depiR5gp.Repositories.Interfaces.IGenericRepository<>), typeof(depiR5gp.Repositories.Implementations.GenericRepository<>));
builder.Services.AddScoped<depiR5gp.Repositories.Interfaces.IUnitOfWork, depiR5gp.Repositories.Implementations.UnitOfWork>();
builder.Services.AddScoped<depiR5gp.Repositories.Interfaces.IUserRepository, depiR5gp.Repositories.Implementations.UserRepository>();
builder.Services.AddScoped<depiR5gp.Repositories.Interfaces.IChefRepository, depiR5gp.Repositories.Implementations.ChefRepository>();
builder.Services.AddScoped<depiR5gp.Repositories.Interfaces.IDishRepository, depiR5gp.Repositories.Implementations.DishRepository>();
builder.Services.AddScoped<depiR5gp.Repositories.Interfaces.ICartRepository, depiR5gp.Repositories.Implementations.CartRepository>();
builder.Services.AddScoped<depiR5gp.Repositories.Interfaces.IOrderRepository, depiR5gp.Repositories.Implementations.OrderRepository>();
builder.Services.AddScoped<depiR5gp.Repositories.Interfaces.IReviewRepository, depiR5gp.Repositories.Implementations.ReviewRepository>();
builder.Services.AddScoped<depiR5gp.Repositories.Interfaces.IConversationRepository, depiR5gp.Repositories.Implementations.ConversationRepository>();
builder.Services.AddScoped<depiR5gp.Repositories.Interfaces.IMessageRepository, depiR5gp.Repositories.Implementations.MessageRepository>();
builder.Services.AddScoped<depiR5gp.Repositories.Interfaces.ISupportRepository, depiR5gp.Repositories.Implementations.SupportRepository>();
// Persistent file storage & ASP.NET Core Data Protection keys (persists across deploys on Azure Linux /home/data)
builder.Services.Configure<StorageOptions>(builder.Configuration.GetSection(StorageOptions.SectionName));
var storageOptions = builder.Configuration.GetSection(StorageOptions.SectionName).Get<StorageOptions>() ?? new StorageOptions();
var dpKeysPath = storageOptions.ResolveDataProtectionKeysPath(builder.Environment);
Directory.CreateDirectory(dpKeysPath);
builder.Services.AddDataProtection()
    .SetApplicationName("SofraDayma")
    .PersistKeysToFileSystem(new DirectoryInfo(dpKeysPath));

builder.Services.AddScoped<IFileService, LocalFileService>();
builder.Services.AddControllersWithViews();
//chef Services
builder.Services.AddScoped<depiR5gp.Services.Interfaces.IChefService, depiR5gp.Services.Implementations.ChefService>();
builder.Services.AddScoped<IDishService, DishService>();

// Database Seeding: Core seeders run whenever Seeding:Enabled=true;
// Demo seeders run when Seeding:EnableDemoData=true (default true in appsettings.Development.json, false in appsettings.json,
// and opt-in on Azure via App Setting Seeding__EnableDemoData=true).
builder.Services.AddSeeders(builder.Configuration);

//Admin Service
builder.Services.AddScoped<IAdminService, AdminService>();
builder.Services.AddScoped<ISupportService, depiR5gp.Services.Implementations.SupportService>();
builder.Services.AddScoped<INotificationService, depiR5gp.Services.Implementations.NotificationService>();

//ChefProfile Service 
builder.Services.AddScoped<IChefProfileService, ChefProfileService>();

// Real-time chat (SignalR)
builder.Services.AddSignalR();
builder.Services.AddSingleton<IPresenceTracker, PresenceTracker>();
builder.Services.AddSingleton<IChatAttachmentStorage, LocalChatAttachmentStorage>();
builder.Services.AddScoped<IChatNotifier, SignalRChatNotifier>();
builder.Services.AddScoped<IChatService, ChatService>();

var app = builder.Build();

// 2. Auto-apply EF Core Migrations & seed database on startup (Works locally & on Azure!)
try
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    app.Logger.LogInformation(
        "Application database: {Database}; server: {Server}",
        db.Database.GetDbConnection().Database,
        db.Database.GetDbConnection().DataSource);

    // Reconcile schema drift from previous migrations if database already has AppUsers
    try
    {
        db.Database.ExecuteSqlRaw(@"
            IF COL_LENGTH('AppUsers', 'role') IS NOT NULL
            BEGIN
                DECLARE @defName sysname;
                SELECT @defName = [d].[name]
                FROM [sys].[default_constraints] [d]
                INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
                WHERE ([d].[parent_object_id] = OBJECT_ID(N'[AppUsers]') AND [c].[name] = N'role');
                IF @defName IS NOT NULL EXEC(N'ALTER TABLE [AppUsers] DROP CONSTRAINT [' + @defName + '];');
                ALTER TABLE [AppUsers] DROP COLUMN [role];
            END;

            IF COL_LENGTH('AppUsers', 'is_suspended') IS NOT NULL
            BEGIN
                DECLARE @suspDefName sysname;
                SELECT @suspDefName = [d].[name]
                FROM [sys].[default_constraints] [d]
                INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
                WHERE ([d].[parent_object_id] = OBJECT_ID(N'[AppUsers]') AND [c].[name] = N'is_suspended');
                IF @suspDefName IS NOT NULL EXEC(N'ALTER TABLE [AppUsers] DROP CONSTRAINT [' + @suspDefName + '];');
                ALTER TABLE [AppUsers] DROP COLUMN [is_suspended];
            END;

            IF OBJECT_ID(N'[AppUsers]', N'U') IS NOT NULL AND COL_LENGTH('AppUsers', 'status') IS NULL
            BEGIN
                ALTER TABLE [AppUsers] ADD [status] nvarchar(20) NOT NULL DEFAULT 'Active';
            END;

            IF OBJECT_ID(N'[AppUsers]', N'U') IS NOT NULL AND COL_LENGTH('AppUsers', 'points_balance') IS NULL
            BEGIN
                ALTER TABLE [AppUsers] ADD [points_balance] int NOT NULL DEFAULT 0;
            END;

            IF OBJECT_ID(N'UserStatusHistories', N'U') IS NULL AND OBJECT_ID(N'[AppUsers]', N'U') IS NOT NULL
            BEGIN
                CREATE TABLE [UserStatusHistories] (
                    [id] int NOT NULL IDENTITY,
                    [user_id] int NOT NULL,
                    [changed_by_user_id] int NULL,
                    [status] nvarchar(20) NOT NULL,
                    [changed_at] datetime2 NOT NULL,
                    [reason] nvarchar(200) NULL,
                    CONSTRAINT [PK_UserStatusHistories] PRIMARY KEY ([id]),
                    CONSTRAINT [CK_UserStatusHistories_status] CHECK (status IN ('Active', 'Suspended', 'Deleted', 'SuspensionPending')),
                    CONSTRAINT [FK_UserStatusHistories_AppUsers_changed_by_user_id] FOREIGN KEY ([changed_by_user_id]) REFERENCES [AppUsers] ([id]) ON DELETE NO ACTION,
                    CONSTRAINT [FK_UserStatusHistories_AppUsers_user_id] FOREIGN KEY ([user_id]) REFERENCES [AppUsers] ([id]) ON DELETE NO ACTION
                );
            END;
        ");
    }
    catch (Exception ex)
    {
        var logger = app.Services.GetRequiredService<ILogger<Program>>();
        logger.LogDebug("Schema reconciliation check: {Message}", ex.Message);
    }

    db.Database.Migrate();

    // Normalize legacy order status strings to the single canonical lifecycle:
    // Pending -> Preparing -> Ready -> Completed (plus Cancelled / Rejected)
    db.Database.ExecuteSqlRaw(@"
        IF OBJECT_ID(N'[Orders]', N'U') IS NOT NULL
        BEGIN
            UPDATE [Orders] SET [status] = N'Completed', [payment_status] = N'Paid' WHERE [status] = N'Delivered';
            UPDATE [Orders] SET [status] = N'Ready' WHERE [status] = N'OutForDelivery';
        END;
    ");

    // Ensure essential Identity roles exist in all environments (Production, Staging, Development)
    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<int>>>();
    foreach (var role in AppRoles.All)
    {
        if (!await roleManager.RoleExistsAsync(role))
        {
            await roleManager.CreateAsync(new IdentityRole<int>(role));
        }
    }
}
catch (Exception ex)
{
    var logger = app.Services.GetRequiredService<ILogger<Program>>();
    logger.LogWarning("⚠️ Could not auto-apply migrations on startup ({Message}). Continuing...", ex.Message);
}

try
{
    await app.SeedDatabaseAsync();
}
catch (Exception ex)
{
    var logger = app.Services.GetRequiredService<ILogger<Program>>();
    logger.LogWarning("⚠️ Could not seed database on startup ({Message}). The application will continue running.", ex.Message);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseForwardedHeaders();
app.UseHttpsRedirection();

var resolvedUploadsPath = storageOptions.ResolveUploadsPath(app.Environment);
Directory.CreateDirectory(resolvedUploadsPath);
var resolvedChatPath = StorageOptions.ResolveChatStoragePath(app.Configuration, app.Environment);
var defaultWwwrootUploads = Path.GetFullPath(Path.Combine(
    app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot"),
    "uploads"));

app.Logger.LogInformation(
    "Storage paths configured — Uploads: {UploadsPath}; ChatAttachments: {ChatPath}; DataProtectionKeys: {DpKeysPath}",
    resolvedUploadsPath,
    resolvedChatPath,
    dpKeysPath);

app.UseStaticFiles();
if (!string.Equals(resolvedUploadsPath, defaultWwwrootUploads, StringComparison.OrdinalIgnoreCase))
{
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(resolvedUploadsPath),
        RequestPath = "/uploads"
    });
}

app.UseRouting();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.MapHub<ChatHub>("/hubs/chat");

app.Run();
