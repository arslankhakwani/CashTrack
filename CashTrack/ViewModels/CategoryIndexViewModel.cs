using CashTrack.Services;

namespace CashTrack.ViewModels;

/// <summary>
/// Lightweight display item for a single category card with current-month progress.
/// </summary>
public class CategoryListItemViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Color { get; set; } = "#0d6efd";
    public string? Icon { get; set; }
    public decimal MonthlyLimit { get; set; }
    public decimal SpentThisMonth { get; set; }
    public decimal RemainingThisMonth { get; set; }
    public decimal PercentUsed { get; set; }
    public int ProgressBarPercent { get; set; }
    public BudgetAlertLevel AlertLevel { get; set; }
}

/// <summary>
/// ViewModel for the Categories index page.
/// </summary>
public class CategoryIndexViewModel
{
    public List<CategoryListItemViewModel> Categories { get; set; } = new();

    /// <summary>
    /// True if the user has ever created a category (active or archived).
    /// Used to show the onboarding default-categories prompt for brand-new users.
    /// </summary>
    public bool HasAnyCategories { get; set; }

    public decimal TotalMonthlyBudget => Categories.Sum(c => c.MonthlyLimit);

    public decimal TotalSpentThisMonth => Categories.Sum(c => c.SpentThisMonth);
}
