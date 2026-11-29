using System.Security.Claims;
using CashTrack.Data;
using CashTrack.Models;
using CashTrack.Services;
using CashTrack.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CashTrack.Controllers;

/// <summary>
/// Manages CRUD operations and filtering for the logged-in user's expenses.
/// Every database query filters strictly by the authenticated user's Id.
/// </summary>
[Authorize]
public class ExpensesController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IBudgetService _budgetService;

    public ExpensesController(ApplicationDbContext context, IBudgetService budgetService)
    {
        _context = context;
        _budgetService = budgetService;
    }

    // GET: /Expenses
    public async Task<IActionResult> Index(
        string? period,
        string? searchNote,
        int? categoryId,
        DateTime? startDate,
        DateTime? endDate)
    {
        var userId = GetUserId();
        var todayUtc = DateTime.UtcNow.Date;

        // Normalize period tab; if a custom date range is provided, use custom range
        var normalizedPeriod = (period ?? "month").Trim().ToLowerInvariant();
        if (normalizedPeriod is not ("today" or "month" or "year"))
        {
            normalizedPeriod = "month";
        }

        // Swap dates gracefully if user entered start > end
        if (startDate.HasValue && endDate.HasValue && startDate.Value.Date > endDate.Value.Date)
        {
            (startDate, endDate) = (endDate, startDate);
        }

        var hasCustomDateRange = startDate.HasValue || endDate.HasValue;
        var activePeriod = hasCustomDateRange ? "custom" : normalizedPeriod;

        var query = _context.Expenses
            .AsNoTracking()
            .Where(e => e.UserId == userId);

        if (hasCustomDateRange)
        {
            if (startDate.HasValue)
            {
                var startUtc = DateTime.SpecifyKind(startDate.Value.Date, DateTimeKind.Utc);
                query = query.Where(e => e.ExpenseDate >= startUtc);
            }

            if (endDate.HasValue)
            {
                var endExclusiveUtc = DateTime.SpecifyKind(endDate.Value.Date.AddDays(1), DateTimeKind.Utc);
                query = query.Where(e => e.ExpenseDate < endExclusiveUtc);
            }
        }
        else
        {
            switch (normalizedPeriod)
            {
                case "today":
                    var tomorrowUtc = todayUtc.AddDays(1);
                    query = query.Where(e => e.ExpenseDate >= todayUtc && e.ExpenseDate < tomorrowUtc);
                    break;

                case "year":
                    var yearStartUtc = new DateTime(todayUtc.Year, 1, 1, 0, 0, 0, DateTimeKind.Utc);
                    var nextYearStartUtc = yearStartUtc.AddYears(1);
                    query = query.Where(e => e.ExpenseDate >= yearStartUtc && e.ExpenseDate < nextYearStartUtc);
                    break;

                default: // "month"
                    var monthStartUtc = new DateTime(todayUtc.Year, todayUtc.Month, 1, 0, 0, 0, DateTimeKind.Utc);
                    var nextMonthStartUtc = monthStartUtc.AddMonths(1);
                    query = query.Where(e => e.ExpenseDate >= monthStartUtc && e.ExpenseDate < nextMonthStartUtc);
                    break;
            }
        }

        var trimmedSearch = searchNote?.Trim();
        if (!string.IsNullOrEmpty(trimmedSearch))
        {
            query = query.Where(e => e.Note != null && e.Note.Contains(trimmedSearch));
        }

        if (categoryId.HasValue)
        {
            query = query.Where(e => e.CategoryId == categoryId.Value);
        }

        var expenses = await query
            .OrderByDescending(e => e.ExpenseDate)
            .ThenByDescending(e => e.CreatedAt)
            .Select(e => new ExpenseListItemViewModel
            {
                Id = e.Id,
                Amount = e.Amount,
                ExpenseDate = e.ExpenseDate,
                Note = e.Note,
                CategoryId = e.CategoryId,
                CategoryName = e.Category != null ? e.Category.Name : "Unknown",
                CategoryColor = e.Category != null ? e.Category.Color : "#6c757d",
                CategoryIcon = e.Category != null ? e.Category.Icon : null,
                CategoryIsActive = e.Category != null && e.Category.IsActive
            })
            .ToListAsync();

        // Load user's categories for the filter dropdown (active first, archived marked clearly)
        var userCategories = await _context.Categories
            .AsNoTracking()
            .Where(c => c.UserId == userId)
            .OrderByDescending(c => c.IsActive)
            .ThenBy(c => c.Name)
            .Select(c => new { c.Id, c.Name, c.IsActive })
            .ToListAsync();

        var filterOptions = userCategories
            .Select(c => new SelectListItem
            {
                Value = c.Id.ToString(),
                Text = c.IsActive ? c.Name : $"{c.Name} (Archived)",
                Selected = categoryId == c.Id
            })
            .ToList();

        var viewModel = new ExpenseIndexViewModel
        {
            Period = activePeriod,
            SearchNote = trimmedSearch,
            CategoryId = categoryId,
            StartDate = startDate?.Date,
            EndDate = endDate?.Date,
            CategoryFilterOptions = filterOptions,
            Expenses = expenses,
            TotalAmount = expenses.Sum(e => e.Amount),
            HasActiveCategories = userCategories.Any(c => c.IsActive)
        };

        return View(viewModel);
    }

    // GET: /Expenses/Create
    public async Task<IActionResult> Create()
    {
        var userId = GetUserId();
        var model = new ExpenseFormViewModel
        {
            ExpenseDate = DateTime.UtcNow.Date,
            Categories = await GetActiveCategoryOptionsAsync(userId)
        };

        return View(model);
    }

    // POST: /Expenses/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ExpenseFormViewModel model)
    {
        var userId = GetUserId();
        model.Note = string.IsNullOrWhiteSpace(model.Note) ? null : model.Note.Trim();

        // Verify the selected category belongs to the logged-in user and is active
        if (model.CategoryId.HasValue)
        {
            var isValidCategory = await _context.Categories.AnyAsync(c =>
                c.Id == model.CategoryId.Value &&
                c.UserId == userId &&
                c.IsActive);

            if (!isValidCategory)
            {
                ModelState.AddModelError(nameof(model.CategoryId), "Please select a valid active category.");
            }
        }

        if (!ModelState.IsValid)
        {
            model.Categories = await GetActiveCategoryOptionsAsync(userId, model.CategoryId);
            return View(model);
        }

        var expense = new Expense
        {
            Amount = Math.Round(model.Amount!.Value, 2, MidpointRounding.AwayFromZero),
            CategoryId = model.CategoryId!.Value,
            ExpenseDate = DateTime.SpecifyKind(model.ExpenseDate.Date, DateTimeKind.Utc),
            Note = model.Note,
            UserId = userId,
            CreatedAt = DateTime.UtcNow
        };

        _context.Expenses.Add(expense);
        await _context.SaveChangesAsync();

        await SetBudgetAlertTempDataAsync(userId, expense.CategoryId);

        TempData["SuccessMessage"] = $"Expense of {expense.Amount:C} was added.";
        return RedirectToAction(nameof(Index));
    }

    // GET: /Expenses/Edit/5
    public async Task<IActionResult> Edit(int id)
    {
        var userId = GetUserId();

        var expense = await _context.Expenses
            .AsNoTracking()
            .Include(e => e.Category)
            .FirstOrDefaultAsync(e => e.Id == id && e.UserId == userId);

        if (expense is null)
        {
            return NotFound();
        }

        var isCategoryActive = expense.Category is { IsActive: true };

        var model = new ExpenseFormViewModel
        {
            Id = expense.Id,
            Amount = expense.Amount,
            CategoryId = isCategoryActive ? expense.CategoryId : null,
            ExpenseDate = expense.ExpenseDate.Date,
            Note = expense.Note,
            ArchivedCategoryName = isCategoryActive ? null : expense.Category?.Name,
            Categories = await GetActiveCategoryOptionsAsync(userId, isCategoryActive ? expense.CategoryId : null)
        };

        return View(model);
    }

    // POST: /Expenses/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, ExpenseFormViewModel model)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        var userId = GetUserId();
        model.Note = string.IsNullOrWhiteSpace(model.Note) ? null : model.Note.Trim();

        // Verify expense belongs to the logged-in user
        var expense = await _context.Expenses
            .Include(e => e.Category)
            .FirstOrDefaultAsync(e => e.Id == id && e.UserId == userId);

        if (expense is null)
        {
            return NotFound();
        }

        // Verify selected category belongs to the logged-in user and is active
        if (model.CategoryId.HasValue)
        {
            var isValidCategory = await _context.Categories.AnyAsync(c =>
                c.Id == model.CategoryId.Value &&
                c.UserId == userId &&
                c.IsActive);

            if (!isValidCategory)
            {
                ModelState.AddModelError(nameof(model.CategoryId), "Please select a valid active category.");
            }
        }

        if (!ModelState.IsValid)
        {
            model.ArchivedCategoryName = expense.Category is { IsActive: false } ? expense.Category.Name : null;
            model.Categories = await GetActiveCategoryOptionsAsync(userId, model.CategoryId);
            return View(model);
        }

        expense.Amount = Math.Round(model.Amount!.Value, 2, MidpointRounding.AwayFromZero);
        expense.CategoryId = model.CategoryId!.Value;
        expense.ExpenseDate = DateTime.SpecifyKind(model.ExpenseDate.Date, DateTimeKind.Utc);
        expense.Note = model.Note;

        await _context.SaveChangesAsync();

        await SetBudgetAlertTempDataAsync(userId, expense.CategoryId);

        TempData["SuccessMessage"] = "Expense was updated.";
        return RedirectToAction(nameof(Index));
    }

    // GET: /Expenses/Delete/5
    public async Task<IActionResult> Delete(int id)
    {
        var userId = GetUserId();

        var expense = await _context.Expenses
            .AsNoTracking()
            .Where(e => e.Id == id && e.UserId == userId)
            .Select(e => new ExpenseListItemViewModel
            {
                Id = e.Id,
                Amount = e.Amount,
                ExpenseDate = e.ExpenseDate,
                Note = e.Note,
                CategoryId = e.CategoryId,
                CategoryName = e.Category != null ? e.Category.Name : "Unknown",
                CategoryColor = e.Category != null ? e.Category.Color : "#6c757d",
                CategoryIcon = e.Category != null ? e.Category.Icon : null,
                CategoryIsActive = e.Category != null && e.Category.IsActive
            })
            .FirstOrDefaultAsync();

        if (expense is null)
        {
            return NotFound();
        }

        return View(expense);
    }

    // POST: /Expenses/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var userId = GetUserId();

        // Verify expense belongs to the logged-in user before deleting
        var expense = await _context.Expenses
            .FirstOrDefaultAsync(e => e.Id == id && e.UserId == userId);

        if (expense is null)
        {
            return NotFound();
        }

        _context.Expenses.Remove(expense);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Expense of {expense.Amount:C} was deleted.";
        return RedirectToAction(nameof(Index));
    }

    private async Task SetBudgetAlertTempDataAsync(string userId, int categoryId)
    {
        var status = await _budgetService.GetCategoryMonthlyStatusAsync(userId, categoryId);
        if (status is null || status.AlertLevel == BudgetAlertLevel.None || string.IsNullOrEmpty(status.AlertMessage))
        {
            return;
        }

        TempData["BudgetAlertType"] = status.AlertLevel == BudgetAlertLevel.Exceeded ? "danger" : "warning";
        TempData["BudgetAlertMessage"] = status.AlertMessage;
        TempData["BudgetAlertDetail"] = $"{status.SpentAmount:C} spent of {status.MonthlyLimit:C} ({status.PercentUsed:0.#}% this month)";
    }

    private string GetUserId()
    {
        return User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new InvalidOperationException("Authenticated user ID claim is missing.");
    }

    private async Task<List<SelectListItem>> GetActiveCategoryOptionsAsync(string userId, int? selectedId = null)
    {
        return await _context.Categories
            .AsNoTracking()
            .Where(c => c.UserId == userId && c.IsActive)
            .OrderBy(c => c.Name)
            .Select(c => new SelectListItem
            {
                Value = c.Id.ToString(),
                Text = c.Name,
                Selected = selectedId == c.Id
            })
            .ToListAsync();
    }
}

