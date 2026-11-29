using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CashTrack.Areas.Identity.Pages.Account.Manage;

/// <summary>
/// Personal data download is removed; redirects cleanly to Delete Account.
/// </summary>
[Authorize]
public class DownloadPersonalDataModel : PageModel
{
    public IActionResult OnGet() => RedirectToPage("./PersonalData");
    public IActionResult OnPost() => RedirectToPage("./PersonalData");
}

