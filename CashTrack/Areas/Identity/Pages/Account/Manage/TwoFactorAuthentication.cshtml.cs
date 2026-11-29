using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CashTrack.Areas.Identity.Pages.Account.Manage;

/// <summary>
/// Two-factor authentication page is disabled; redirects cleanly to Profile settings.
/// </summary>
[Authorize]
public class TwoFactorAuthenticationModel : PageModel
{
    public IActionResult OnGet() => RedirectToPage("./Index");
    public IActionResult OnPost() => RedirectToPage("./Index");
}

