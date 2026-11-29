using System.ComponentModel.DataAnnotations;
using System.Text.Encodings.Web;
using CashTrack.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CashTrack.Areas.Identity.Pages.Account.Manage;

[Authorize]
public class IndexModel : PageModel
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IEmailSender _emailSender;

    public IndexModel(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        IEmailSender emailSender)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _emailSender = emailSender;
    }

    public string? Username { get; set; }

    [TempData]
    public string? StatusMessage { get; set; }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public class InputModel
    {
        [Required(ErrorMessage = "First name is required.")]
        [StringLength(50, ErrorMessage = "First name cannot exceed 50 characters.")]
        [Display(Name = "First Name")]
        public string FirstName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Last name is required.")]
        [StringLength(50, ErrorMessage = "Last name cannot exceed 50 characters.")]
        [Display(Name = "Last Name")]
        public string LastName { get; set; } = string.Empty;

        [Phone(ErrorMessage = "Please enter a valid phone number.")]
        [Display(Name = "Phone Number")]
        public string? PhoneNumber { get; set; }
    }

    private async Task LoadAsync(ApplicationUser user)
    {
        Username = await _userManager.GetUserNameAsync(user);
        var phoneNumber = await _userManager.GetPhoneNumberAsync(user);

        Input = new InputModel
        {
            FirstName = user.FirstName,
            LastName = user.LastName,
            PhoneNumber = phoneNumber
        };
    }

    public async Task<IActionResult> OnGetAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return NotFound("Unable to load user profile.");
        }

        await LoadAsync(user);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return NotFound("Unable to load user profile.");
        }

        if (!ModelState.IsValid)
        {
            Username = await _userManager.GetUserNameAsync(user);
            return Page();
        }

        var trimmedFirst = Input.FirstName.Trim();
        var trimmedLast = Input.LastName.Trim();
        var trimmedPhone = string.IsNullOrWhiteSpace(Input.PhoneNumber) ? null : Input.PhoneNumber.Trim();

        var nameChanged = user.FirstName != trimmedFirst || user.LastName != trimmedLast;
        if (nameChanged)
        {
            user.FirstName = trimmedFirst;
            user.LastName = trimmedLast;
            var updateResult = await _userManager.UpdateAsync(user);
            if (!updateResult.Succeeded)
            {
                StatusMessage = "Error: Unable to update your name.";
                return RedirectToPage();
            }
        }

        var currentPhone = await _userManager.GetPhoneNumberAsync(user);
        var phoneChanged = trimmedPhone != currentPhone;
        if (phoneChanged)
        {
            var phoneResult = await _userManager.SetPhoneNumberAsync(user, trimmedPhone);
            if (!phoneResult.Succeeded)
            {
                StatusMessage = "Error: Unable to update your phone number.";
                return RedirectToPage();
            }
        }

        if ((nameChanged || phoneChanged) && !string.IsNullOrWhiteSpace(user.Email))
        {
            var safeFirst = HtmlEncoder.Default.Encode(user.FirstName);
            var safeFull = HtmlEncoder.Default.Encode(user.FullName);
            var safePhone = HtmlEncoder.Default.Encode(trimmedPhone ?? "Not set");

            await _emailSender.SendEmailAsync(
                user.Email,
                "Your CashTrack profile was updated",
                $@"<p style=""margin-top:0;"">Hi {safeFirst},</p>
                   <p>Your CashTrack profile details were updated on <strong>{DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC</strong>.</p>
                   <p><strong>Name:</strong> {safeFull}<br /><strong>Phone:</strong> {safePhone}</p>
                   <p style=""font-size:13px;color:#6B7280;"">If you did not make this update, please change your password or contact support.</p>");
        }

        await _signInManager.RefreshSignInAsync(user);
        StatusMessage = "Your profile has been updated.";
        return RedirectToPage();
    }
}

