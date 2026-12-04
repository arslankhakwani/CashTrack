using System.ComponentModel.DataAnnotations;
using CashTrack.Data;
using CashTrack.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CashTrack.Areas.Identity.Pages.Account.Manage;

[Authorize]
public class DeleteAccountModel : PageModel
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly ApplicationDbContext _context;
    private readonly ILogger<DeleteAccountModel> _logger;

    public DeleteAccountModel(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        ApplicationDbContext context,
        ILogger<DeleteAccountModel> logger)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _context = context;
        _logger = logger;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public bool RequirePassword { get; set; }

    public int ExpenseCount { get; set; }

    public int CategoryCount { get; set; }

    public class InputModel
    {
        [DataType(DataType.Password)]
        [Display(Name = "Current Password")]
        public string? Password { get; set; }

        [Display(Name = "I understand this action is permanent and cannot be undone.")]
        public bool ConfirmDeletion { get; set; }
    }

    public async Task<IActionResult> OnGetAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return NotFound("Unable to load user.");
        }

        await LoadSummaryAsync(user);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return NotFound("Unable to load user.");
        }

        RequirePassword = await _userManager.HasPasswordAsync(user);

        if (!Input.ConfirmDeletion)
        {
            ModelState.AddModelError("Input.ConfirmDeletion", "Please confirm that you understand deleting your account is permanent.");
        }

        if (RequirePassword)
        {
            if (string.IsNullOrEmpty(Input.Password))
            {
                ModelState.AddModelError("Input.Password", "Please enter your current password to confirm account deletion.");
            }
            else if (!await _userManager.CheckPasswordAsync(user, Input.Password))
            {
                ModelState.AddModelError("Input.Password", "Incorrect password. Please try again.");
            }
        }

        if (!ModelState.IsValid)
        {
            await LoadSummaryAsync(user);
            return Page();
        }

        var userId = user.Id;
        var deleteResult = IdentityResult.Failed();

        var strategy = _context.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();

            // Delete user-owned domain records in FK-safe order (Expenses -> Categories -> AspNetUsers).
            // ExecuteDeleteAsync deletes directly in SQL so Category soft-delete interception does not block full account removal.
            await _context.Expenses
                .Where(e => e.UserId == userId)
                .ExecuteDeleteAsync();

            await _context.Categories
                .Where(c => c.UserId == userId)
                .ExecuteDeleteAsync();

            deleteResult = await _userManager.DeleteAsync(user);
            if (!deleteResult.Succeeded)
            {
                await transaction.RollbackAsync();
                return;
            }

            await transaction.CommitAsync();
        });

        if (!deleteResult.Succeeded)
        {
            _logger.LogError("Unexpected error occurred while deleting a user account.");
            ModelState.AddModelError(string.Empty, "Unable to delete your account right now. Please try again.");
            await LoadSummaryAsync(user);
            return Page();
        }

        await _signInManager.SignOutAsync();
        _logger.LogInformation("A user account and its associated records were permanently deleted.");

        return RedirectToPage("/Account/AccountDeleted", new { area = "Identity" });
    }

    private async Task LoadSummaryAsync(ApplicationUser user)
    {
        RequirePassword = await _userManager.HasPasswordAsync(user);
        ExpenseCount = await _context.Expenses
            .AsNoTracking()
            .CountAsync(e => e.UserId == user.Id);
        CategoryCount = await _context.Categories
            .AsNoTracking()
            .CountAsync(c => c.UserId == user.Id);
    }
}

