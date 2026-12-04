using System.Globalization;
using CashTrack.Data;
using CashTrack.Models;
using CashTrack.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Infrastructure;

// Configure QuestPDF Community license at application startup
QuestPDF.Settings.License = LicenseType.Community;

// Configure Pakistan Rupee (PKR / Rs.) formatting globally across views, alerts, and PDFs
var pkrCulture = (CultureInfo)CultureInfo.GetCultureInfo("en-PK").Clone();
pkrCulture.NumberFormat.CurrencySymbol = "Rs. ";
pkrCulture.NumberFormat.CurrencyPositivePattern = 0; // Rs. 1,234.50
pkrCulture.NumberFormat.CurrencyNegativePattern = 1; // -Rs. 1,234.50
pkrCulture.NumberFormat.CurrencyDecimalDigits = 2;

CultureInfo.DefaultThreadCurrentCulture = pkrCulture;
CultureInfo.DefaultThreadCurrentUICulture = pkrCulture;

var builder = WebApplication.CreateBuilder(args);

// Persist Data Protection keys to a deploy-safe folder (configurable via DataProtection:KeysPath)
// so shared IIS app-pool recycles and deployments keep 14-day login cookies & anti-forgery tokens valid
var configuredKeysPath = builder.Configuration["DataProtection:KeysPath"];
var keysDirectory = !string.IsNullOrWhiteSpace(configuredKeysPath)
    ? configuredKeysPath.Trim()
    : Path.Combine(builder.Environment.ContentRootPath, "App_Data", "keys");
Directory.CreateDirectory(keysDirectory);
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(keysDirectory))
    .SetApplicationName("CashTrack");

// Configure SQL Server (LocalDB in development, MonsterASP.NET SQL Server in production)
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

builder.Services.AddDefaultIdentity<ApplicationUser>(options =>
    {
        options.SignIn.RequireConfirmedAccount = false;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>();

// 14-day persistent authentication cookie (SlidingExpiration controlled by Auth:SlidingExpiration)
var sessionLifetime = TimeSpan.FromDays(14);
var slidingExpiration = builder.Configuration.GetValue<bool>("Auth:SlidingExpiration", true);

builder.Services.ConfigureApplicationCookie(options =>
{
    options.ExpireTimeSpan = sessionLifetime;
    options.SlidingExpiration = slidingExpiration;
    options.Cookie.MaxAge = sessionLifetime;
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.IsEssential = true;
});

// Keep password changes immediately invalidating existing sessions on other devices via security stamp
builder.Services.Configure<SecurityStampValidatorOptions>(options =>
{
    options.ValidationInterval = TimeSpan.Zero;
});

// Register application services & SMTP email sender
builder.Services.Configure<SmtpSettings>(builder.Configuration.GetSection("Smtp"));
builder.Services.AddTransient<IEmailSender, SmtpEmailSender>();
builder.Services.AddScoped<IBudgetService, BudgetService>();
builder.Services.AddScoped<IPdfReportService, PdfReportService>();

// Add MVC controllers and views
builder.Services.AddControllersWithViews();

var app = builder.Build();

// Automatically apply pending EF Core migrations on startup (creates tables on new production DB)
using (var scope = app.Services.CreateScope())
{
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    try
    {
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        dbContext.Database.Migrate();
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "An error occurred while applying EF Core database migrations at startup.");
        throw;
    }
}

// Apply PKR (Rs.) culture on every HTTP request
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(pkrCulture),
    SupportedCultures = new List<CultureInfo> { pkrCulture },
    SupportedUICultures = new List<CultureInfo> { pkrCulture }
});

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

// Serve PWA manifest, service worker, offline page, and icons with required MIME types and headers
var pwaContentTypeProvider = new FileExtensionContentTypeProvider();
pwaContentTypeProvider.Mappings[".webmanifest"] = "application/manifest+json";

app.UseWhen(
    context =>
        context.Request.Path.Equals("/manifest.webmanifest", StringComparison.OrdinalIgnoreCase) ||
        context.Request.Path.Equals("/service-worker.js", StringComparison.OrdinalIgnoreCase) ||
        context.Request.Path.Equals("/offline.html", StringComparison.OrdinalIgnoreCase) ||
        context.Request.Path.StartsWithSegments("/icons", StringComparison.OrdinalIgnoreCase),
    pwaStaticBranch =>
    {
        pwaStaticBranch.UseStaticFiles(new StaticFileOptions
        {
            ContentTypeProvider = pwaContentTypeProvider,
            OnPrepareResponse = ctx =>
            {
                if (ctx.Context.Request.Path.Equals("/service-worker.js", StringComparison.OrdinalIgnoreCase))
                {
                    ctx.Context.Response.Headers.CacheControl = "no-cache";
                    ctx.Context.Response.Headers["Service-Worker-Allowed"] = "/";
                }
            }
        });
    });

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

// Remove built-in Identity UI Two-Factor & DownloadPersonalData endpoints, and redirect legacy PersonalData routes to DeleteAccount
string[] removedIdentityPaths =
[
    "/Identity/Account/Manage/TwoFactorAuthentication",
    "/Identity/Account/Manage/EnableAuthenticator",
    "/Identity/Account/Manage/Disable2fa",
    "/Identity/Account/Manage/ResetAuthenticator",
    "/Identity/Account/Manage/GenerateRecoveryCodes",
    "/Identity/Account/Manage/ShowRecoveryCodes",
    "/Identity/Account/Manage/DownloadPersonalData",
    "/Identity/Account/LoginWith2fa",
    "/Identity/Account/LoginWithRecoveryCode"
];

app.Use(async (context, next) =>
{
    var requestPath = context.Request.Path.Value ?? string.Empty;

    if (requestPath.Equals("/Identity/Account/Manage/PersonalData", StringComparison.OrdinalIgnoreCase) ||
        requestPath.Equals("/Identity/Account/Manage/DeletePersonalData", StringComparison.OrdinalIgnoreCase))
    {
        context.Response.Redirect("/Identity/Account/Manage/DeleteAccount");
        return;
    }

    foreach (var removedPath in removedIdentityPaths)
    {
        if (requestPath.Equals(removedPath, StringComparison.OrdinalIgnoreCase))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }
    }

    if (HttpMethods.IsGet(context.Request.Method) &&
        context.Request.Path.Equals("/", StringComparison.Ordinal) &&
        string.Equals(context.Request.Query["source"], "pwa", StringComparison.OrdinalIgnoreCase) &&
        context.User.Identity?.IsAuthenticated == true)
    {
        context.Response.Redirect("/Dashboard?source=pwa");
        return;
    }

    await next();
});

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapRazorPages();

app.Run();
