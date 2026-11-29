using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace CashTrack.ViewModels;

/// <summary>
/// ViewModel for creating and editing a Category with both client and server validation.
/// </summary>
public class CategoryFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Category name is required.")]
    [StringLength(50, ErrorMessage = "Category name cannot exceed 50 characters.")]
    [Remote(
        action: "IsNameAvailable",
        controller: "Categories",
        AdditionalFields = nameof(Id),
        ErrorMessage = "You already have a category with this name.")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Color is required.")]
    [StringLength(7)]
    [RegularExpression("^#([A-Fa-f0-9]{6}|[A-Fa-f0-9]{3})$", ErrorMessage = "Color must be a valid hex code (e.g., #0d6efd).")]
    public string Color { get; set; } = "#0d6efd";

    [StringLength(50, ErrorMessage = "Icon cannot exceed 50 characters.")]
    public string? Icon { get; set; }

    [Required(ErrorMessage = "Monthly limit is required.")]
    [Range(typeof(decimal), "0.01", "999999999999.99", ErrorMessage = "Monthly limit must be greater than 0.")]
    [Display(Name = "Monthly Limit")]
    public decimal? MonthlyLimit { get; set; }
}

