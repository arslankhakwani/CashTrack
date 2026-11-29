using System.ComponentModel.DataAnnotations;
using System.Text.Encodings.Web;
using CashTrack.Data;
using CashTrack.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CashTrack.Areas.Identity.Pages.Account.Manage;

[Authorize]
public class DeletePersonalDataModel : PageModel
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly ApplicationDbContext _context;
    private readonly IEmailSender _emailSender;
    private readonly ILogger<DeletePersonalDataModel> _logger;

    public DeletePersonalDataModel(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        ApplicationDbContext context,
        IEmailSender emailSender,
        ILogger<DeletePersonalDataModel> logger)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _context = context;
        _emailSender = emailSender;
        _logger = logger;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public bool RequirePassword { get; set; }
    public string UserEmail { get; set; } = string.Empty;
    public int CategoryCount { get; set; }
    public int ExpenseCount { get; set; }

    public class InputModel
    {
        [Required(ErrorMessage = "Please enter your current password to confirm account deletion.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;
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
        if (RequirePassword)
        {
            if (!ModelState.IsValid)
            {
                await LoadSummaryAsync(user);
                return Page();
            }

            if (!await _userManager.CheckPasswordAsync(user, Input.Password))
            {
                ModelState.AddModelError(nameof(Input.Password), "Incorrect password.");
                await LoadSummaryAsync(user);
                return Page();
            }
        }

        var userId = user.Id;
        var userEmail = user.Email;
        var firstName = string.IsNullOrWhiteSpace(user.FirstName) ? "there" : user.FirstName;

        // Atomically delete child rows (Expenses -> Categories) strictly scoped to this userId before deleting AspNetUsers
        await using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            await _context.Expenses
                .Where(e => e.UserId == userId)
                .ExecuteDeleteAsync();

            await _context.Categories
                .Where(c => c.UserId == userId)
                .ExecuteDeleteAsync();

            var deleteResult = await _userManager.DeleteAsync(user);
            if (!deleteResult.Succeeded)
            {
                await transaction.RollbackAsync();
                foreach (var error in deleteResult.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }

                await LoadSummaryAsync(user);
                return Page();
            }

            await transaction.CommitAsync();
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            _logger.LogError(ex, "Failed to delete account for user {UserId}.", userId);
            ModelState.AddModelError(string.Empty, "An unexpected error occurred while deleting your account. Please try again.");
            await LoadSummaryAsync(user);
            return Page();
        }

        await _signInManager.SignOutAsync();
        _logger.LogInformation("User with ID '{UserId}' permanently deleted their account.", userId);

        if (!string.IsNullOrWhiteSpace(userEmail))
        {
            var safeName = HtmlEncoder.Default.Encode(firstName);
            await _emailSender.SendEmailAsync(
                userEmail,
                "Your CashTrack account has been deleted",
                $@"<p style=""margin-top:0;"">Hi {safeName},</p>
                   <p>Your CashTrack account and all associated categories and expenses were permanently deleted on <strong>{DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC</strong>.</p>
                   <p style=""font-size:13px;color:#6B7280;"">Thank you for using CashTrack. You're welcome back anytime.</p>");
        }

        return Redirect("~/");
    }

    private async Task LoadSummaryAsync(ApplicationUser user)
    {
        RequirePassword = await _userManager.HasPasswordAsync(user);
        UserEmail = user.Email ?? user.UserName ?? string.Empty;

        CategoryCount = await _context.Categories
            .AsNoTracking()
            .CountAsync(c => c.UserId == user.Id);

        ExpenseCount = await _context.Expenses
            .AsNoTracking()
            .CountAsync(e => e.UserId == user.Id);
    }
}

