using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace CashTrack.ViewModels;

/// <summary>
/// ViewModel for creating and editing an Expense with client and server validation.
/// </summary>
public class ExpenseFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Amount is required.")]
    [Range(typeof(decimal), "0.01", "999999999999.99", ErrorMessage = "Amount must be greater than 0.")]
    public decimal? Amount { get; set; }

    [Required(ErrorMessage = "Please select a category.")]
    [Display(Name = "Category")]
    public int? CategoryId { get; set; }

    [Required(ErrorMessage = "Date is required.")]
    [DataType(DataType.Date)]
    [Display(Name = "Date")]
    public DateTime ExpenseDate { get; set; } = DateTime.UtcNow.Date;

    [StringLength(200, ErrorMessage = "Note cannot exceed 200 characters.")]
    public string? Note { get; set; }

    /// <summary>
    /// Active categories belonging to the logged-in user for the dropdown.
    /// </summary>
    public List<SelectListItem> Categories { get; set; } = new();

    /// <summary>
    /// Set on Edit when the expense's previous category has been deactivated.
    /// </summary>
    public string? ArchivedCategoryName { get; set; }
}

