using CashTrack.Data;
using Microsoft.EntityFrameworkCore;

namespace CashTrack.Services;

/// <summary>
/// EF Core implementation of IBudgetService.
/// All queries strictly filter by userId so users only ever access their own data.
/// </summary>
public class BudgetService : IBudgetService
{
    private readonly ApplicationDbContext _context;

    public BudgetService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<CategoryBudgetStatus?> GetCategoryMonthlyStatusAsync(
        string userId,
        int categoryId,
        int? year = null,
        int? month = null)
    {
        var category = await _context.Categories
            .AsNoTracking()
            .Where(c => c.Id == categoryId && c.UserId == userId)
            .Select(c => new
            {
                c.Id,
                c.Name,
                c.Color,
                c.Icon,
                c.MonthlyLimit
            })
            .FirstOrDefaultAsync();

        if (category is null)
        {
            return null;
        }

        var (monthStartUtc, nextMonthStartUtc) = GetUtcMonthRange(year, month);

        var spentAmount = await _context.Expenses
            .AsNoTracking()
            .Where(e =>
                e.UserId == userId &&
                e.CategoryId == categoryId &&
                e.ExpenseDate >= monthStartUtc &&
                e.ExpenseDate < nextMonthStartUtc)
            .SumAsync(e => (decimal?)e.Amount) ?? 0m;

        return new CategoryBudgetStatus
        {
            CategoryId = category.Id,
            CategoryName = category.Name,
            Color = category.Color,
            Icon = category.Icon,
            MonthlyLimit = category.MonthlyLimit,
            SpentAmount = spentAmount
        };
    }

    public async Task<List<CategoryBudgetStatus>> GetAllActiveCategoryMonthlyStatusesAsync(
        string userId,
        int? year = null,
        int? month = null)
    {
        var (monthStartUtc, nextMonthStartUtc) = GetUtcMonthRange(year, month);

        var activeCategories = await _context.Categories
            .AsNoTracking()
            .Where(c => c.UserId == userId && c.IsActive)
            .OrderBy(c => c.Name)
            .Select(c => new
            {
                c.Id,
                c.Name,
                c.Color,
                c.Icon,
                c.MonthlyLimit
            })
            .ToListAsync();

        if (activeCategories.Count == 0)
        {
            return new List<CategoryBudgetStatus>();
        }

        // Single grouped query for the user's current-month expenses by category
        var spentByCategory = await _context.Expenses
            .AsNoTracking()
            .Where(e =>
                e.UserId == userId &&
                e.ExpenseDate >= monthStartUtc &&
                e.ExpenseDate < nextMonthStartUtc)
            .GroupBy(e => e.CategoryId)
            .Select(g => new
            {
                CategoryId = g.Key,
                Total = g.Sum(e => e.Amount)
            })
            .ToDictionaryAsync(x => x.CategoryId, x => x.Total);

        return activeCategories
            .Select(c => new CategoryBudgetStatus
            {
                CategoryId = c.Id,
                CategoryName = c.Name,
                Color = c.Color,
                Icon = c.Icon,
                MonthlyLimit = c.MonthlyLimit,
                SpentAmount = spentByCategory.GetValueOrDefault(c.Id, 0m)
            })
            .ToList();
    }

    private static (DateTime MonthStartUtc, DateTime NextMonthStartUtc) GetUtcMonthRange(int? year, int? month)
    {
        var nowUtc = DateTime.UtcNow;
        var targetYear = year ?? nowUtc.Year;
        var targetMonth = month ?? nowUtc.Month;
        var monthStartUtc = new DateTime(targetYear, targetMonth, 1, 0, 0, 0, DateTimeKind.Utc);
        return (monthStartUtc, monthStartUtc.AddMonths(1));
    }
}

