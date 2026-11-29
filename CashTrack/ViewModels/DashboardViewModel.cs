using CashTrack.Services;

namespace CashTrack.ViewModels;

/// <summary>
/// Compact display item for the Dashboard "Recent expenses" card.
/// </summary>
public class RecentExpenseItemViewModel
{
    public int Id { get; set; }
    public decimal Amount { get; set; }
    public DateTime ExpenseDate { get; set; }
    public string? Note { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string CategoryColor { get; set; } = "#6c757d";
}

/// <summary>
/// ViewModel for the logged-in user's Dashboard home page.
/// </summary>
public class DashboardViewModel
{
    public string DisplayName { get; set; } = "there";

    // Stat card totals (UTC-scoped)
    public decimal SpentToday { get; set; }
    public decimal SpentThisWeek { get; set; }
    public decimal SpentThisMonth { get; set; }
    public decimal SpentThisYear { get; set; }

    // Hero card metrics for the currently selected month
    public decimal SelectedMonthTotal { get; set; }
    public decimal PreviousMonthTotal { get; set; }
    public decimal TotalMonthlyBudget { get; set; }

    public decimal MonthVsLastDiff => SelectedMonthTotal - PreviousMonthTotal;

    public decimal? MonthVsLastPercent =>
        CategoryComparisonItemViewModel.CalculatePercentChange(PreviousMonthTotal, SelectedMonthTotal);

    public string MonthVsLastLabel =>
        CategoryComparisonItemViewModel.FormatPercentChange(PreviousMonthTotal, SelectedMonthTotal, MonthVsLastPercent);

    public decimal OverallBudgetPercentUsed => TotalMonthlyBudget > 0m
        ? Math.Round((SelectedMonthTotal / TotalMonthlyBudget) * 100m, 1, MidpointRounding.AwayFromZero)
        : 0m;

    public int OverallBudgetBarPercent => TotalMonthlyBudget > 0m
        ? (int)Math.Clamp(Math.Round((SelectedMonthTotal / TotalMonthlyBudget) * 100m, MidpointRounding.AwayFromZero), 0m, 100m)
        : 0;

    /// <summary>
    /// Selected month formatted as "yyyy-MM".
    /// </summary>
    public string SelectedMonthValue { get; set; } = string.Empty;

    /// <summary>
    /// Human-readable selected month label (e.g., "November 2026").
    /// </summary>
    public string SelectedMonthLabel { get; set; } = string.Empty;

    /// <summary>
    /// All active categories with their spending vs. monthly limit for the selected month.
    /// </summary>
    public List<CategoryBudgetStatus> AllCategoryLimits { get; set; } = new();

    /// <summary>
    /// Active categories currently at >= 80% (Warning) or >= 100% (Exceeded) of their monthly limit.
    /// </summary>
    public List<CategoryBudgetStatus> NearOrOverLimitCategories { get; set; } = new();

    /// <summary>
    /// Last 5 expenses recorded by the logged-in user.
    /// </summary>
    public List<RecentExpenseItemViewModel> RecentExpenses { get; set; } = new();
}
