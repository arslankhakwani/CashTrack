using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CashTrack.Models;

/// <summary>
/// Represents a single expense entry recorded by a user.
/// </summary>
public class Expense
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Amount is required.")]
    [Range(typeof(decimal), "0.01", "999999999999.99", ErrorMessage = "Amount must be greater than 0.")]
    [Column(TypeName = "decimal(18,2)")]
    public decimal Amount { get; set; }

    [Required(ErrorMessage = "Category is required.")]
    [Display(Name = "Category")]
    public int CategoryId { get; set; }

    [Required(ErrorMessage = "Expense date is required.")]
    [DataType(DataType.Date)]
    [Display(Name = "Expense Date")]
    public DateTime ExpenseDate { get; set; } = DateTime.UtcNow.Date;

    [StringLength(200, ErrorMessage = "Note cannot exceed 200 characters.")]
    public string? Note { get; set; }

    [Required]
    [StringLength(450)]
    public string UserId { get; set; } = string.Empty;

    /// <summary>
    /// UTC timestamp when this expense record was created.
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public Category? Category { get; set; }

    public ApplicationUser? User { get; set; }
}

