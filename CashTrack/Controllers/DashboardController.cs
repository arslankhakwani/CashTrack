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
/// Main Dashboard for logged-in users with spending summaries, category bar chart data,
/// and budget limit alerts. All queries filter strictly by the authenticated user's Id.
/// </summary>
[Authorize]
public class DashboardController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IBudgetService _budgetService;

    public DashboardController(ApplicationDbContext context, IBudgetService budgetService)
    {
        _context = context;
        _budgetService = budgetService;
    }

    // GET: /Dashboard
    public async Task<IActionResult> Index(string? month = null)
    {
        var userId = GetUserId();
        var todayUtc = DateTime.UtcNow.Date;
        var tomorrowUtc = todayUtc.AddDays(1);

        // Monday-based UTC week range
        var daysSinceMonday = ((int)todayUtc.DayOfWeek + 6) % 7;
        var weekStartUtc = todayUtc.AddDays(-daysSinceMonday);
        var nextWeekStartUtc = weekStartUtc.AddDays(7);

        var currentMonthStartUtc = new DateTime(todayUtc.Year, todayUtc.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var nextMonthStartUtc = currentMonthStartUtc.AddMonths(1);
        var currentYearStartUtc = new DateTime(todayUtc.Year, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var nextYearStartUtc = currentYearStartUtc.AddYears(1);

        var (selectedYear, selectedMonth) = ParseMonthOrDefault(month, todayUtc);
        var selectedMonthStartUtc = new DateTime(selectedYear, selectedMonth, 1, 0, 0, 0, DateTimeKind.Utc);
        var selectedNextMonthStartUtc = selectedMonthStartUtc.AddMonths(1);
        var previousMonthStartUtc = selectedMonthStartUtc.AddMonths(-1);

        // User-scoped summary totals leveraging IX_Expenses_UserId_ExpenseDate
        var spentToday = await _context.Expenses
            .AsNoTracking()
            .Where(e => e.UserId == userId && e.ExpenseDate >= todayUtc && e.ExpenseDate < tomorrowUtc)
            .SumAsync(e => (decimal?)e.Amount) ?? 0m;

        var spentThisWeek = await _context.Expenses
            .AsNoTracking()
            .Where(e => e.UserId == userId && e.ExpenseDate >= weekStartUtc && e.ExpenseDate < nextWeekStartUtc)
            .SumAsync(e => (decimal?)e.Amount) ?? 0m;

        var spentThisMonth = await _context.Expenses
            .AsNoTracking()
            .Where(e => e.UserId == userId && e.ExpenseDate >= currentMonthStartUtc && e.ExpenseDate < nextMonthStartUtc)
            .SumAsync(e => (decimal?)e.Amount) ?? 0m;

        var spentThisYear = await _context.Expenses
            .AsNoTracking()
            .Where(e => e.UserId == userId && e.ExpenseDate >= currentYearStartUtc && e.ExpenseDate < nextYearStartUtc)
            .SumAsync(e => (decimal?)e.Amount) ?? 0m;

        var selectedMonthTotal = selectedMonthStartUtc == currentMonthStartUtc
            ? spentThisMonth
            : await _context.Expenses
                .AsNoTracking()
                .Where(e => e.UserId == userId && e.ExpenseDate >= selectedMonthStartUtc && e.ExpenseDate < selectedNextMonthStartUtc)
                .SumAsync(e => (decimal?)e.Amount) ?? 0m;

        var previousMonthTotal = await _context.Expenses
            .AsNoTracking()
            .Where(e => e.UserId == userId && e.ExpenseDate >= previousMonthStartUtc && e.ExpenseDate < selectedMonthStartUtc)
            .SumAsync(e => (decimal?)e.Amount) ?? 0m;

        // Reuse IBudgetService for all active category limits and alerts in the selected month
        var allStatuses = await _budgetService.GetAllActiveCategoryMonthlyStatusesAsync(
            userId, selectedYear, selectedMonth);

        var orderedLimits = allStatuses
            .OrderByDescending(s => s.PercentUsed)
            .ThenByDescending(s => s.SpentAmount)
            .ThenBy(s => s.CategoryName)
            .ToList();

        var nearOrOverLimit = orderedLimits
            .Where(s => s.AlertLevel is BudgetAlertLevel.Warning or BudgetAlertLevel.Exceeded)
            .ToList();

        // Last 5 expenses belonging strictly to the logged-in user
        var recentExpenses = await _context.Expenses
            .AsNoTracking()
            .Where(e => e.UserId == userId)
            .OrderByDescending(e => e.ExpenseDate)
            .ThenByDescending(e => e.CreatedAt)
            .Take(5)
            .Select(e => new RecentExpenseItemViewModel
            {
                Id = e.Id,
                Amount = e.Amount,
                ExpenseDate = e.ExpenseDate,
                Note = e.Note,
                CategoryName = e.Category != null ? e.Category.Name : "Unknown",
                CategoryColor = e.Category != null ? e.Category.Color : "#6c757d"
            })
            .ToListAsync();

        var userFirstName = await _context.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.FirstName)
            .FirstOrDefaultAsync();

        var viewModel = new DashboardViewModel
        {
            DisplayName = !string.IsNullOrWhiteSpace(userFirstName)
                ? userFirstName
                : ExtractFriendlyName(User.Identity?.Name),
            SpentToday = spentToday,
            SpentThisWeek = spentThisWeek,
            SpentThisMonth = spentThisMonth,
            SpentThisYear = spentThisYear,
            SelectedMonthTotal = selectedMonthTotal,
            PreviousMonthTotal = previousMonthTotal,
            TotalMonthlyBudget = orderedLimits.Sum(s => s.MonthlyLimit),
            SelectedMonthValue = selectedMonthStartUtc.ToString("yyyy-MM", CultureInfo.InvariantCulture),
            SelectedMonthLabel = selectedMonthStartUtc.ToString("MMMM yyyy", CultureInfo.InvariantCulture),
            AllCategoryLimits = orderedLimits,
            NearOrOverLimitCategories = nearOrOverLimit,
            RecentExpenses = recentExpenses
        };

        return View(viewModel);
    }

    // GET: /Dashboard/CategorySpendingData?month=2026-11
    // JSON endpoint used by Chart.js and the month switcher, filtered strictly by logged-in user.
    [HttpGet]
    public async Task<IActionResult> CategorySpendingData(string? month = null)
    {
        var userId = GetUserId();
        var todayUtc = DateTime.UtcNow.Date;
        var (year, monthNumber) = ParseMonthOrDefault(month, todayUtc);

        var monthStartUtc = new DateTime(year, monthNumber, 1, 0, 0, 0, DateTimeKind.Utc);
        var nextMonthStartUtc = monthStartUtc.AddMonths(1);
        var previousMonthStartUtc = monthStartUtc.AddMonths(-1);

        // Group spending per category for the selected month, sorted highest first
        var categorySpending = await _context.Expenses
            .AsNoTracking()
            .Where(e =>
                e.UserId == userId &&
                e.ExpenseDate >= monthStartUtc &&
                e.ExpenseDate < nextMonthStartUtc)
            .GroupBy(e => new
            {
                e.CategoryId,
                Name = e.Category != null ? e.Category.Name : "Unknown",
                Color = e.Category != null ? e.Category.Color : "#6c757d"
            })
            .Select(g => new
            {
                categoryId = g.Key.CategoryId,
                categoryName = g.Key.Name,
                color = g.Key.Color,
                total = g.Sum(e => e.Amount)
            })
            .OrderByDescending(x => x.total)
            .ThenBy(x => x.categoryName)
            .ToListAsync();

        var previousMonthTotal = await _context.Expenses
            .AsNoTracking()
            .Where(e =>
                e.UserId == userId &&
                e.ExpenseDate >= previousMonthStartUtc &&
                e.ExpenseDate < monthStartUtc)
            .SumAsync(e => (decimal?)e.Amount) ?? 0m;

        // Return all active category limits + near/over-limit alerts for the selected month
        var statuses = await _budgetService.GetAllActiveCategoryMonthlyStatusesAsync(userId, year, monthNumber);
        var orderedLimits = statuses
            .OrderByDescending(s => s.PercentUsed)
            .ThenByDescending(s => s.SpentAmount)
            .ThenBy(s => s.CategoryName)
            .Select(s => new
            {
                categoryId = s.CategoryId,
                categoryName = s.CategoryName,
                color = s.Color,
                spentAmount = s.SpentAmount,
                monthlyLimit = s.MonthlyLimit,
                remainingAmount = s.RemainingAmount,
                percentUsed = s.PercentUsed,
                progressBarPercent = s.ProgressBarPercent,
                alertLevel = s.AlertLevel.ToString()
            })
            .ToList();

        var alerts = orderedLimits
            .Where(s => s.alertLevel is nameof(BudgetAlertLevel.Warning) or nameof(BudgetAlertLevel.Exceeded))
            .ToList();

        var totalSpent = categorySpending.Sum(x => x.total);
        var totalMonthlyBudget = statuses.Sum(s => s.MonthlyLimit);
        var percentChange = CategoryComparisonItemViewModel.CalculatePercentChange(previousMonthTotal, totalSpent);

        return Json(new
        {
            monthValue = monthStartUtc.ToString("yyyy-MM", CultureInfo.InvariantCulture),
            monthLabel = monthStartUtc.ToString("MMMM yyyy", CultureInfo.InvariantCulture),
            totalSpent,
            previousMonthTotal,
            vsLastDiff = totalSpent - previousMonthTotal,
            vsLastLabel = CategoryComparisonItemViewModel.FormatPercentChange(previousMonthTotal, totalSpent, percentChange),
            totalMonthlyBudget,
            items = categorySpending,
            categoryLimits = orderedLimits,
            alerts
        });
    }

    // GET: /Dashboard/Compare?month=2026-11
    [HttpGet]
    public async Task<IActionResult> Compare(string? month = null)
    {
        var userId = GetUserId();
        var viewModel = await BuildCompareViewModelAsync(userId, month);
        return View(viewModel);
    }

    // GET: /Dashboard/CompareData?month=2026-11
    // JSON endpoint for the Chart.js grouped bar chart, filtered strictly by logged-in user.
    [HttpGet]
    public async Task<IActionResult> CompareData(string? month = null)
    {
        var userId = GetUserId();
        var viewModel = await BuildCompareViewModelAsync(userId, month);

        return Json(new
        {
            selectedMonthValue = viewModel.SelectedMonthValue,
            currentMonthLabel = viewModel.CurrentMonthLabel,
            previousMonthLabel = viewModel.PreviousMonthLabel,
            items = viewModel.Items.Select(i => new
            {
                categoryId = i.CategoryId,
                categoryName = i.CategoryName,
                color = i.CategoryColor,
                previousMonthAmount = i.PreviousMonthAmount,
                currentMonthAmount = i.CurrentMonthAmount,
                difference = i.Difference,
                percentChange = i.PercentChange,
                percentChangeDisplay = i.PercentChangeDisplay
            })
        });
    }

    // Redirects to the Reports page with the selected month pre-filled
    [HttpGet]
    public IActionResult DownloadReport(string? month = null)
    {
        return RedirectToAction("Index", "Reports", new { month });
    }

    private async Task<CompareViewModel> BuildCompareViewModelAsync(string userId, string? month)
    {
        var todayUtc = DateTime.UtcNow.Date;
        var (year, monthNumber) = ParseMonthOrDefault(month, todayUtc);

        var currentMonthStartUtc = new DateTime(year, monthNumber, 1, 0, 0, 0, DateTimeKind.Utc);
        var nextMonthStartUtc = currentMonthStartUtc.AddMonths(1);
        var previousMonthStartUtc = currentMonthStartUtc.AddMonths(-1);

        // Single user-scoped query covering both previous and selected months
        var groupedExpenses = await _context.Expenses
            .AsNoTracking()
            .Where(e =>
                e.UserId == userId &&
                e.ExpenseDate >= previousMonthStartUtc &&
                e.ExpenseDate < nextMonthStartUtc)
            .GroupBy(e => new
            {
                e.CategoryId,
                Name = e.Category != null ? e.Category.Name : "Unknown",
                Color = e.Category != null ? e.Category.Color : "#6c757d",
                IsCurrentMonth = e.ExpenseDate >= currentMonthStartUtc
            })
            .Select(g => new
            {
                g.Key.CategoryId,
                g.Key.Name,
                g.Key.Color,
                g.Key.IsCurrentMonth,
                Total = g.Sum(e => e.Amount)
            })
            .ToListAsync();

        var items = groupedExpenses
            .GroupBy(x => x.CategoryId)
            .Select(g =>
            {
                var first = g.First();
                return new CategoryComparisonItemViewModel
                {
                    CategoryId = g.Key,
                    CategoryName = first.Name,
                    CategoryColor = first.Color,
                    PreviousMonthAmount = g.Where(x => !x.IsCurrentMonth).Sum(x => x.Total),
                    CurrentMonthAmount = g.Where(x => x.IsCurrentMonth).Sum(x => x.Total)
                };
            })
            .OrderByDescending(i => i.CurrentMonthAmount)
            .ThenByDescending(i => i.PreviousMonthAmount)
            .ThenBy(i => i.CategoryName)
            .ToList();

        return new CompareViewModel
        {
            SelectedMonthValue = currentMonthStartUtc.ToString("yyyy-MM", CultureInfo.InvariantCulture),
            CurrentMonthLabel = currentMonthStartUtc.ToString("MMMM yyyy", CultureInfo.InvariantCulture),
            PreviousMonthLabel = previousMonthStartUtc.ToString("MMMM yyyy", CultureInfo.InvariantCulture),
            Items = items
        };
    }

    private string GetUserId()
    {
        return User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new InvalidOperationException("Authenticated user ID claim is missing.");
    }

    private static string ExtractFriendlyName(string? userName)
    {
        if (string.IsNullOrWhiteSpace(userName))
        {
            return "there";
        }

        var localPart = userName.Split('@')[0].Trim();
        if (string.IsNullOrEmpty(localPart))
        {
            return "there";
        }

        return char.ToUpperInvariant(localPart[0]) + localPart[1..];
    }

    private static (int Year, int Month) ParseMonthOrDefault(string? month, DateTime fallbackUtc)
    {
        if (!string.IsNullOrWhiteSpace(month) &&
            DateTime.TryParseExact(
                month.Trim(),
                "yyyy-MM",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var parsed))
        {
            return (parsed.Year, parsed.Month);
        }

        return (fallbackUtc.Year, fallbackUtc.Month);
    }
}

