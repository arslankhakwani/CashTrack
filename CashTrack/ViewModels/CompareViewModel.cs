namespace CashTrack.ViewModels;

/// <summary>
/// Per-category spending comparison between the selected month and the previous month.
/// </summary>
public class CategoryComparisonItemViewModel
{
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string CategoryColor { get; set; } = "#6c757d";
    public decimal PreviousMonthAmount { get; set; }
    public decimal CurrentMonthAmount { get; set; }

    public decimal Difference => CurrentMonthAmount - PreviousMonthAmount;

    /// <summary>
    /// Null when PreviousMonthAmount is 0 and CurrentMonthAmount > 0 (new spending with no baseline).
    /// </summary>
    public decimal? PercentChange => CalculatePercentChange(PreviousMonthAmount, CurrentMonthAmount);

    public string PercentChangeDisplay => FormatPercentChange(PreviousMonthAmount, CurrentMonthAmount, PercentChange);

    internal static decimal? CalculatePercentChange(decimal previous, decimal current)
    {
        if (previous == 0m)
        {
            return current == 0m ? 0m : null;
        }

        return Math.Round(((current - previous) / previous) * 100m, 1, MidpointRounding.AwayFromZero);
    }

    internal static string FormatPercentChange(decimal previous, decimal current, decimal? percentChange)
    {
        if (previous == 0m)
        {
            return current == 0m ? "0%" : "New";
        }

        if (!percentChange.HasValue || percentChange.Value == 0m)
        {
            return "0%";
        }

        return percentChange.Value > 0m
            ? $"+{percentChange.Value:0.#}%"
            : $"{percentChange.Value:0.#}%";
    }
}

/// <summary>
/// ViewModel for the Month-over-Month Compare page.
/// </summary>
public class CompareViewModel
{
    public string SelectedMonthValue { get; set; } = string.Empty;
    public string CurrentMonthLabel { get; set; } = string.Empty;
    public string PreviousMonthLabel { get; set; } = string.Empty;

    public List<CategoryComparisonItemViewModel> Items { get; set; } = new();

    public decimal TotalPreviousMonth => Items.Sum(i => i.PreviousMonthAmount);
    public decimal TotalCurrentMonth => Items.Sum(i => i.CurrentMonthAmount);
    public decimal TotalDifference => TotalCurrentMonth - TotalPreviousMonth;

    public decimal? TotalPercentChange =>
        CategoryComparisonItemViewModel.CalculatePercentChange(TotalPreviousMonth, TotalCurrentMonth);

    public string TotalPercentChangeDisplay =>
        CategoryComparisonItemViewModel.FormatPercentChange(TotalPreviousMonth, TotalCurrentMonth, TotalPercentChange);
}

