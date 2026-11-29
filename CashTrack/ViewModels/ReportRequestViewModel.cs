using System.ComponentModel.DataAnnotations;

namespace CashTrack.ViewModels;

/// <summary>
/// Category checkbox option shown on the Reports page.
/// </summary>
public class ReportCategoryOption
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Color { get; set; } = "#6c757d";
    public bool IsActive { get; set; }
}

/// <summary>
/// ViewModel for configuring and requesting a PDF expense report.
/// </summary>
public class ReportRequestViewModel
{
    /// <summary>
    /// "month" or "year".
    /// </summary>
    [Required]
    public string PeriodType { get; set; } = "month";

    /// <summary>
    /// Selected month formatted as "yyyy-MM" when PeriodType == "month".
    /// </summary>
    [Display(Name = "Month")]
    public string SelectedMonth { get; set; } = DateTime.UtcNow.ToString("yyyy-MM");

    /// <summary>
    /// Selected year when PeriodType == "year".
    /// </summary>
    [Range(2000, 2100, ErrorMessage = "Please select a valid year.")]
    [Display(Name = "Year")]
    public int SelectedYear { get; set; } = DateTime.UtcNow.Year;

    /// <summary>
    /// True to include all categories; false to filter by SelectedCategoryIds.
    /// </summary>
    public bool IncludeAllCategories { get; set; } = true;

    /// <summary>
    /// Checked category IDs when IncludeAllCategories is false.
    /// </summary>
    public List<int> SelectedCategoryIds { get; set; } = new();

    /// <summary>
    /// All categories belonging to the logged-in user.
    /// </summary>
    public List<ReportCategoryOption> AvailableCategories { get; set; } = new();

    /// <summary>
    /// Year options rendered in the Year dropdown.
    /// </summary>
    public List<int> AvailableYears { get; set; } = new();
}

