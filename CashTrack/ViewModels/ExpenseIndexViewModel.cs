using Microsoft.AspNetCore.Mvc.Rendering;

namespace CashTrack.ViewModels;

/// <summary>
/// Display projection for a single expense row/card.
/// </summary>
public class ExpenseListItemViewModel
{
    public int Id { get; set; }
    public decimal Amount { get; set; }
    public DateTime ExpenseDate { get; set; }
    public string? Note { get; set; }
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string CategoryColor { get; set; } = "#6c757d";
    public string? CategoryIcon { get; set; }
    public bool CategoryIsActive { get; set; }
}

/// <summary>
/// ViewModel for the Expenses index page with period tabs, search, category/date filters, and total.
/// </summary>
public class ExpenseIndexViewModel
{
    /// <summary>
    /// Active tab: "today", "month", "year", or "custom" when a custom date range is applied.
    /// </summary>
    public string Period { get; set; } = "month";

    public string? SearchNote { get; set; }

    public int? CategoryId { get; set; }

    public DateTime? StartDate { get; set; }

    public DateTime? EndDate { get; set; }

    public List<SelectListItem> CategoryFilterOptions { get; set; } = new();

    public List<ExpenseListItemViewModel> Expenses { get; set; } = new();

    public decimal TotalAmount { get; set; }

    public bool HasActiveCategories { get; set; }

    public bool HasActiveFilters =>
        !string.IsNullOrWhiteSpace(SearchNote) ||
        CategoryId.HasValue ||
        StartDate.HasValue ||
        EndDate.HasValue;

    public string PeriodLabel => Period switch
    {
        "today" => "Today",
        "month" => "This Month",
        "year" => "This Year",
        "custom" => "Custom Date Range",
        _ => "This Month"
    };
}

