namespace CashTrack.Services;

/// <summary>
/// Budget threshold status for a category in a given month.
/// </summary>
public enum BudgetAlertLevel
{
    None,
    Warning,  // >= 80% and < 100%
    Exceeded  // >= 100%
}

/// <summary>
/// Monthly spending vs. budget summary for a single category.
/// Reusable across Categories, Expenses, and Dashboard views.
/// </summary>
public class CategoryBudgetStatus
{
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string Color { get; set; } = "#0d6efd";
    public string? Icon { get; set; }
    public decimal MonthlyLimit { get; set; }
    public decimal SpentAmount { get; set; }

    public decimal RemainingAmount => MonthlyLimit - SpentAmount;

    public decimal PercentUsed => MonthlyLimit > 0m
        ? Math.Round((SpentAmount / MonthlyLimit) * 100m, 1, MidpointRounding.AwayFromZero)
        : 0m;

    /// <summary>
    /// Clamped 0–100 percentage for Bootstrap progress bar width.
    /// </summary>
    public int ProgressBarPercent => MonthlyLimit > 0m
        ? (int)Math.Clamp(Math.Round((SpentAmount / MonthlyLimit) * 100m, MidpointRounding.AwayFromZero), 0m, 100m)
        : 0;

    /// <summary>
    /// Exact decimal threshold comparison:
    /// >= 100% => Exceeded; >= 80% and < 100% => Warning; otherwise None.
    /// </summary>
    public BudgetAlertLevel AlertLevel
    {
        get
        {
            if (MonthlyLimit <= 0m)
            {
                return BudgetAlertLevel.None;
            }

            if (SpentAmount >= MonthlyLimit)
            {
                return BudgetAlertLevel.Exceeded;
            }

            if (SpentAmount >= MonthlyLimit * 0.80m)
            {
                return BudgetAlertLevel.Warning;
            }

            return BudgetAlertLevel.None;
        }
    }

    public string? AlertMessage => AlertLevel switch
    {
        BudgetAlertLevel.Warning => $"You're close to your limit for {CategoryName}",
        BudgetAlertLevel.Exceeded => $"You've exceeded your limit for {CategoryName}",
        _ => null
    };
}

/// <summary>
/// Calculates user-scoped monthly spending vs. category budget limits.
/// </summary>
public interface IBudgetService
{
    /// <summary>
    /// Calculates the spent total and alert level for a single category in the specified UTC month
    /// (defaults to the current UTC month).
    /// </summary>
    Task<CategoryBudgetStatus?> GetCategoryMonthlyStatusAsync(
        string userId,
        int categoryId,
        int? year = null,
        int? month = null);

    /// <summary>
    /// Returns all active categories for the user paired with their total spent in the specified UTC month
    /// (defaults to the current UTC month).
    /// </summary>
    Task<List<CategoryBudgetStatus>> GetAllActiveCategoryMonthlyStatusesAsync(
        string userId,
        int? year = null,
        int? month = null);
}

