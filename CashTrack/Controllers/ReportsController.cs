using System.Globalization;
using System.Security.Claims;
using CashTrack.Data;
using CashTrack.Services;
using CashTrack.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CashTrack.Controllers;

/// <summary>
/// Generates user-scoped downloadable PDF expense reports.
/// Every query strictly filters by the logged-in user's Id.
/// </summary>
[Authorize]
public class ReportsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IPdfReportService _pdfReportService;

    public ReportsController(ApplicationDbContext context, IPdfReportService pdfReportService)
    {
        _context = context;
        _pdfReportService = pdfReportService;
    }

    // GET: /Reports
    [HttpGet]
    public async Task<IActionResult> Index(string? month = null)
    {
        var userId = GetUserId();
        var nowUtc = DateTime.UtcNow;

        var selectedMonth = nowUtc.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        var selectedYear = nowUtc.Year;

        if (!string.IsNullOrWhiteSpace(month) &&
            DateTime.TryParseExact(month.Trim(), "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            selectedMonth = parsed.ToString("yyyy-MM", CultureInfo.InvariantCulture);
            selectedYear = parsed.Year;
        }

        var model = new ReportRequestViewModel
        {
            PeriodType = "month",
            SelectedMonth = selectedMonth,
            SelectedYear = selectedYear,
            IncludeAllCategories = true
        };

        await PopulateOptionsAsync(userId, model);
        return View(model);
    }

    // POST: /Reports/ExportPdf
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ExportPdf(ReportRequestViewModel model)
    {
        var userId = GetUserId();
        var periodType = (model.PeriodType ?? "month").Trim().ToLowerInvariant();
        if (periodType is not ("month" or "year"))
        {
            ModelState.AddModelError(nameof(model.PeriodType), "Please choose Month or Year.");
        }

        DateTime startUtc = default;
        DateTime endExclusiveUtc = default;
        string periodLabel = string.Empty;
        string filePeriodSuffix = string.Empty;

        if (periodType == "month")
        {
            if (string.IsNullOrWhiteSpace(model.SelectedMonth) ||
                !DateTime.TryParseExact(model.SelectedMonth.Trim(), "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedMonth))
            {
                ModelState.AddModelError(nameof(model.SelectedMonth), "Please select a valid month.");
            }
            else
            {
                startUtc = new DateTime(parsedMonth.Year, parsedMonth.Month, 1, 0, 0, 0, DateTimeKind.Utc);
                endExclusiveUtc = startUtc.AddMonths(1);
                periodLabel = startUtc.ToString("MMMM yyyy", CultureInfo.InvariantCulture);
                filePeriodSuffix = startUtc.ToString("yyyy-MM", CultureInfo.InvariantCulture);
            }
        }
        else if (periodType == "year")
        {
            if (model.SelectedYear < 2000 || model.SelectedYear > 2100)
            {
                ModelState.AddModelError(nameof(model.SelectedYear), "Please select a valid year.");
            }
            else
            {
                startUtc = new DateTime(model.SelectedYear, 1, 1, 0, 0, 0, DateTimeKind.Utc);
                endExclusiveUtc = startUtc.AddYears(1);
                periodLabel = $"Year {model.SelectedYear}";
                filePeriodSuffix = model.SelectedYear.ToString(CultureInfo.InvariantCulture);
            }
        }

        List<int>? verifiedCategoryIds = null;
        string categoryScopeLabel = "All Categories";

        if (!model.IncludeAllCategories)
        {
            var requestedIds = (model.SelectedCategoryIds ?? new List<int>()).Distinct().ToList();
            if (requestedIds.Count == 0)
            {
                ModelState.AddModelError(nameof(model.SelectedCategoryIds), "Please select at least one category, or choose All Categories.");
            }
            else
            {
                // Verify selected category IDs strictly belong to the logged-in user
                var userSelectedCategories = await _context.Categories
                    .AsNoTracking()
                    .Where(c => c.UserId == userId && requestedIds.Contains(c.Id))
                    .OrderBy(c => c.Name)
                    .Select(c => new { c.Id, c.Name })
                    .ToListAsync();

                if (userSelectedCategories.Count == 0)
                {
                    ModelState.AddModelError(nameof(model.SelectedCategoryIds), "Please select at least one valid category.");
                }
                else
                {
                    verifiedCategoryIds = userSelectedCategories.Select(c => c.Id).ToList();
                    categoryScopeLabel = string.Join(", ", userSelectedCategories.Select(c => c.Name));
                }
            }
        }

        if (!ModelState.IsValid)
        {
            await PopulateOptionsAsync(userId, model);
            return View("Index", model);
        }

        // Query strictly the logged-in user's expenses for the selected period & categories
        var query = _context.Expenses
            .AsNoTracking()
            .Where(e =>
                e.UserId == userId &&
                e.ExpenseDate >= startUtc &&
                e.ExpenseDate < endExclusiveUtc);

        if (verifiedCategoryIds is not null)
        {
            query = query.Where(e => verifiedCategoryIds.Contains(e.CategoryId));
        }

        var expenses = await query
            .OrderByDescending(e => e.ExpenseDate)
            .ThenByDescending(e => e.CreatedAt)
            .Select(e => new ExpenseReportRow
            {
                ExpenseDate = e.ExpenseDate,
                CategoryName = e.Category != null ? e.Category.Name : "Unknown",
                CategoryColor = e.Category != null ? e.Category.Color : "#6c757d",
                Note = e.Note,
                Amount = e.Amount
            })
            .ToListAsync();

        var categoryTotals = expenses
            .GroupBy(e => new { e.CategoryName, e.CategoryColor })
            .Select(g => new CategoryReportTotal
            {
                CategoryName = g.Key.CategoryName,
                CategoryColor = g.Key.CategoryColor,
                ExpenseCount = g.Count(),
                TotalAmount = g.Sum(x => x.Amount)
            })
            .OrderByDescending(c => c.TotalAmount)
            .ThenBy(c => c.CategoryName)
            .ToList();

        var currentUser = await _context.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.FirstName, u.LastName, u.Email })
            .FirstOrDefaultAsync();

        var fullName = $"{currentUser?.FirstName} {currentUser?.LastName}".Trim();
        var userDisplay = !string.IsNullOrWhiteSpace(fullName)
            ? $"{fullName} ({currentUser?.Email ?? User.Identity?.Name})"
            : (User.Identity?.Name ?? "User");

        var reportData = new ExpenseReportData
        {
            Title = "CashTrack Expense Report",
            UserName = userDisplay,
            PeriodLabel = periodLabel,
            CategoryScopeLabel = categoryScopeLabel,
            GeneratedAtUtc = DateTime.UtcNow,
            Expenses = expenses,
            CategoryTotals = categoryTotals,
            GrandTotal = expenses.Sum(e => e.Amount)
        };

        var pdfBytes = _pdfReportService.GenerateExpenseReportPdf(reportData);
        var fileName = $"CashTrack-Report-{filePeriodSuffix}.pdf";

        return File(pdfBytes, "application/pdf", fileName);
    }

    private async Task PopulateOptionsAsync(string userId, ReportRequestViewModel model)
    {
        model.AvailableCategories = await _context.Categories
            .AsNoTracking()
            .Where(c => c.UserId == userId)
            .OrderByDescending(c => c.IsActive)
            .ThenBy(c => c.Name)
            .Select(c => new ReportCategoryOption
            {
                Id = c.Id,
                Name = c.Name,
                Color = c.Color,
                IsActive = c.IsActive
            })
            .ToListAsync();

        var currentYear = DateTime.UtcNow.Year;
        var earliestYear = await _context.Expenses
            .AsNoTracking()
            .Where(e => e.UserId == userId)
            .Select(e => (int?)e.ExpenseDate.Year)
            .MinAsync() ?? currentYear;

        var startYear = Math.Min(earliestYear, currentYear - 2);
        var years = new List<int>();
        for (var y = currentYear; y >= startYear; y--)
        {
            years.Add(y);
        }

        model.AvailableYears = years;
    }

    private string GetUserId()
    {
        return User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new InvalidOperationException("Authenticated user ID claim is missing.");
    }
}

