using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.Encodings.Web;
using CashTrack.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;

namespace CashTrack.Areas.Identity.Pages.Account;

[AllowAnonymous]
public class ForgotPasswordModel : PageModel
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IEmailSender _emailSender;

    public ForgotPasswordModel(UserManager<ApplicationUser> userManager, IEmailSender emailSender)
    {
        _userManager = userManager;
        _emailSender = emailSender;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public class InputModel
    {
        [Required(ErrorMessage = "Email is required.")]
        [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
        public string Email { get; set; } = string.Empty;
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var email = Input.Email.Trim();
        var user = await _userManager.FindByEmailAsync(email);

        // Always redirect to the confirmation page to avoid revealing whether an email exists
        if (user is null)
        {
            return RedirectToPage("./ForgotPasswordConfirmation");
        }

        var code = await _userManager.GeneratePasswordResetTokenAsync(user);
        var encodedCode = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code));

        var callbackUrl = Url.Page(
            "/Account/ResetPassword",
            pageHandler: null,
            values: new { area = "Identity", code = encodedCode, email = user.Email },
            protocol: Request.Scheme);

        var safeName = HtmlEncoder.Default.Encode(string.IsNullOrWhiteSpace(user.FirstName) ? "there" : user.FirstName);
        var safeUrl = HtmlEncoder.Default.Encode(callbackUrl ?? string.Empty);

        await _emailSender.SendEmailAsync(
            user.Email!,
            "Reset your CashTrack password",
            $@"<p style=""margin-top:0;"">Hi {safeName},</p>
               <p>We received a request to reset your CashTrack password. Click the button below to choose a new password:</p>
               <p style=""margin:24px 0;text-align:center;"">
                 <a href=""{safeUrl}"" style=""display:inline-block;padding:12px 24px;background-color:#0F9D8A;color:#FFFFFF;text-decoration:none;border-radius:10px;font-weight:600;"">Reset Password</a>
               </p>
               <p style=""font-size:13px;color:#6B7280;"">If you didn't request this, you can safely ignore this email.</p>");

        return RedirectToPage("./ForgotPasswordConfirmation");
    }
}

