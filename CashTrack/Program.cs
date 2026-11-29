using System.Globalization;
using CashTrack.Data;
using CashTrack.Models;
using CashTrack.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Localization;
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

// Persist Data Protection keys so shared IIS app-pool recycles keep login cookies & anti-forgery tokens valid
var keysDirectory = Path.Combine(builder.Environment.ContentRootPath, "App_Data", "keys");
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
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapRazorPages();

app.Run();
