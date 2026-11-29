using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CashTrack.Models;

/// <summary>
/// Represents an expense category owned by a specific user.
/// Categories are soft-deleted using IsActive rather than hard-deleted.
/// </summary>
public class Category
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Category name is required.")]
    [StringLength(50, ErrorMessage = "Category name cannot exceed 50 characters.")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Color is required.")]
    [StringLength(7)]
    [RegularExpression("^#([A-Fa-f0-9]{6}|[A-Fa-f0-9]{3})$", ErrorMessage = "Color must be a valid hex code (e.g., #0d6efd).")]
    public string Color { get; set; } = "#0d6efd";

    [StringLength(50, ErrorMessage = "Icon cannot exceed 50 characters.")]
    public string? Icon { get; set; }

    [Required(ErrorMessage = "Monthly limit is required.")]
    [Range(typeof(decimal), "0.01", "999999999999.99", ErrorMessage = "Monthly limit must be greater than 0.")]
    [Column(TypeName = "decimal(18,2)")]
    [Display(Name = "Monthly Limit")]
    public decimal MonthlyLimit { get; set; }

    /// <summary>
    /// Soft-delete flag. Set to false instead of deleting the category record.
    /// </summary>
    public bool IsActive { get; set; } = true;

    [Required]
    [StringLength(450)]
    public string UserId { get; set; } = string.Empty;

    // Navigation properties
    public ApplicationUser? User { get; set; }

    public ICollection<Expense> Expenses { get; set; } = new List<Expense>();
}

