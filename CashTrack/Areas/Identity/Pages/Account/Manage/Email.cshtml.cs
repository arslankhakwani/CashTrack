using CashTrack.Models;
using CashTrack.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;

namespace CashTrack.Areas.Identity.Pages.Account.Manage;

/// <summary>
/// Displays the logged-in user's email address as read-only.
/// Email changes are intentionally disabled; users are directed to contact support.
/// </summary>
[Authorize]
public class EmailModel : PageModel
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SmtpSettings _smtpSettings;

    public EmailModel(UserManager<ApplicationUser> userManager, IOptions<SmtpSettings> smtpOptions)
    {
        _userManager = userManager;
        _smtpSettings = smtpOptions.Value;
    }

    public string? Email { get; set; }

    public string SupportEmail =>
        string.IsNullOrWhiteSpace(_smtpSettings.SupportEmail)
            ? "support@cashtrack.app"
            : _smtpSettings.SupportEmail;

    [TempData]
    public string? StatusMessage { get; set; }

    public async Task<IActionResult> OnGetAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return NotFound("Unable to load user.");
        }

        Email = await _userManager.GetEmailAsync(user);
        return Page();
    }

    // Block any direct POST attempts to change email
    public IActionResult OnPostAsync()
    {
        StatusMessage = $"Email address cannot be changed directly. Please contact support at {SupportEmail}.";
        return RedirectToPage();
    }
}

