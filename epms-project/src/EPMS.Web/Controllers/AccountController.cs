using System.Text;
using EPMS.Infrastructure.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace EPMS.Web.Controllers;

/// <summary>
/// SCR-01 — Login & session resume (ASP.NET Core Identity, Spec §8.1/DEC-01).
/// v2.0 Phase 0 (#2): lockout-on-failure enabled, TOTP MFA (authenticator app) enrollment + challenge,
/// and anti-enumeration password reset delivered through the real NotificationDeliveryService.
/// Language switching (Phase 2) sets the RequestLocalization culture cookie.
/// </summary>
[AllowAnonymous]
public sealed class AccountController : Controller
{
    private readonly SignInManager<IdentityUser> _signIn;
    private readonly UserManager<IdentityUser> _users;
    private readonly NotificationDeliveryService _notify;

    public AccountController(SignInManager<IdentityUser> signIn, UserManager<IdentityUser> users, NotificationDeliveryService notify)
    {
        _signIn = signIn; _users = users; _notify = notify;
    }

    [HttpGet("/Account/Login")]
    public IActionResult Login(string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View();
    }

    [HttpPost("/Account/Login")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Login(string email, string password, string? returnUrl = null)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            ViewData["Error"] = "Email and password are required.";
            ViewData["ReturnUrl"] = returnUrl;
            return View();
        }
        // v2.0: lockoutOnFailure TRUE — 5 failed attempts lock the account (Identity options).
        var result = await _signIn.PasswordSignInAsync(email, password, isPersistent: true, lockoutOnFailure: true);
        if (result.Succeeded)
        {
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)) return Redirect(returnUrl);
            return RedirectToAction("Mine", "Dashboard");
        }
        if (result.RequiresTwoFactor)
        {
            return RedirectToAction(nameof(VerifyCode), new { returnUrl });
        }
        if (result.IsLockedOut)
        {
            ViewData["Error"] = "This account is locked out after too many failed sign-in attempts. Try again later or contact an administrator.";
        }
        else
        {
            ViewData["Error"] = "Invalid credentials.";
        }
        ViewData["ReturnUrl"] = returnUrl;
        return View();
    }

    // ---- MFA (authenticator app / TOTP) ----

    [HttpGet("/Account/VerifyCode")]
    public async Task<IActionResult> VerifyCode(string? returnUrl = null)
    {
        var user = await _signIn.GetTwoFactorAuthenticationUserAsync();
        if (user is null) return RedirectToAction(nameof(Login));
        ViewData["ReturnUrl"] = returnUrl;
        return View();
    }

    [HttpPost("/Account/VerifyCode")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> VerifyCode(string code, string? returnUrl = null, bool rememberMe = false)
    {
        var user = await _signIn.GetTwoFactorAuthenticationUserAsync();
        if (user is null) return RedirectToAction(nameof(Login));
        code = (code ?? "").Replace(" ", "").Replace("-", "");
        var result = await _signIn.TwoFactorSignInAsync("Authenticator", code, isPersistent: rememberMe, rememberClient: false);
        if (result.Succeeded)
        {
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)) return Redirect(returnUrl);
            return RedirectToAction("Mine", "Dashboard");
        }
        ViewData["Error"] = "Invalid authenticator code. Please try again.";
        ViewData["ReturnUrl"] = returnUrl;
        return View();
    }

    [HttpGet("/Account/EnableAuthenticator")]
    [Authorize]
    public async Task<IActionResult> EnableAuthenticator()
    {
        var user = await _users.GetUserAsync(User);
        if (user is null) return Challenge();
        var unformattedKey = await _users.GetAuthenticationTokenAsync(user, TokenOptions.DefaultAuthenticatorProvider, "AuthenticatorKey");
        if (string.IsNullOrEmpty(unformattedKey))
        {
            unformattedKey = GenerateKey();
            await _users.SetAuthenticationTokenAsync(user, TokenOptions.DefaultAuthenticatorProvider, "AuthenticatorKey", unformattedKey);
        }
        string formatted = FormatKey(unformattedKey);
        string issuer = "EPMS BSC";
        string qrUri = $"otpauth://totp/{Uri.EscapeDataString(issuer)}:{Uri.EscapeDataString(user.Email ?? user.UserName ?? "user")}?secret={unformattedKey}&issuer={Uri.EscapeDataString(issuer)}&digits=6";
        ViewData["SharedKey"] = formatted;
        ViewData["QrUri"] = qrUri;
        ViewData["TwoFactorEnabled"] = await _users.GetTwoFactorEnabledAsync(user);
        return View();
    }

    [HttpPost("/Account/EnableAuthenticator")]
    [ValidateAntiForgeryToken]
    [Authorize]
    public async Task<IActionResult> EnableAuthenticator(string code)
    {
        var user = await _users.GetUserAsync(User);
        if (user is null) return Challenge();
        code = (code ?? "").Replace(" ", "").Replace("-", "");
        bool ok = await _users.VerifyTwoFactorTokenAsync(user, _users.Options.Tokens.AuthenticatorTokenProvider, code);
        if (!ok)
        {
            ViewData["Error"] = "That code did not validate. Check your authenticator app and try again.";
            return await EnableAuthenticatorView(user);
        }
        await _users.SetTwoFactorEnabledAsync(user, true);
        TempData["StatusMessage"] = "Authenticator two-factor authentication is now enabled.";
        return RedirectToAction("Mine", "Dashboard");
    }

    [HttpPost("/Account/DisableAuthenticator")]
    [ValidateAntiForgeryToken]
    [Authorize]
    public async Task<IActionResult> DisableAuthenticator()
    {
        var user = await _users.GetUserAsync(User);
        if (user is null) return Challenge();
        await _users.SetTwoFactorEnabledAsync(user, false);
        TempData["StatusMessage"] = "Authenticator two-factor authentication is disabled.";
        return RedirectToAction("Mine", "Dashboard");
    }

    private async Task<IActionResult> EnableAuthenticatorView(IdentityUser user)
    {
        var key = await _users.GetAuthenticationTokenAsync(user, TokenOptions.DefaultAuthenticatorProvider, "AuthenticatorKey") ?? "";
        ViewData["SharedKey"] = FormatKey(key);
        ViewData["QrUri"] = $"otpauth://totp/EPMS%20BSC:{Uri.EscapeDataString(user.Email ?? "user")}?secret={key}&issuer=EPMS%20BSC&digits=6";
        ViewData["TwoFactorEnabled"] = await _users.GetTwoFactorEnabledAsync(user);
        return View("EnableAuthenticator");
    }

    private static string GenerateKey()
    {
        // Authenticator apps expect a base32 secret in the otpauth:// URI (RFC 4648, no padding).
        var bytes = System.Security.Cryptography.RandomNumberGenerator.GetBytes(20);
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var sb = new StringBuilder();
        int buffer = 0, bits = 0;
        foreach (var b in bytes)
        {
            buffer = (buffer << 8) | b; bits += 8;
            while (bits >= 5) { bits -= 5; sb.Append(alphabet[(buffer >> bits) & 31]); }
        }
        if (bits > 0) sb.Append(alphabet[(buffer << (5 - bits)) & 31]);
        return sb.ToString();
    }

    private static string FormatKey(string key)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < key.Length; i++)
        {
            if (i > 0 && i % 4 == 0) sb.Append(' ');
            sb.Append(key[i]);
        }
        return sb.ToString();
    }

    // ---- Password reset (anti-enumeration; delivered via NotificationDeliveryService) ----

    [HttpGet("/Account/ForgotPassword")]
    public IActionResult ForgotPassword() => View();

    [HttpPost("/Account/ForgotPassword")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> ForgotPassword(string email)
    {
        // Always show the same confirmation whether or not the account exists.
        const string message = "If an account exists for that email, a password-reset link has been sent.";
        if (!string.IsNullOrWhiteSpace(email))
        {
            var user = await _users.FindByEmailAsync(email);
            if (user is not null && await _users.IsEmailConfirmedAsync(user))
            {
                string token = await _users.GeneratePasswordResetTokenAsync(user);
                string resetLink = Url.Action(nameof(ResetPassword), "Account", new { email = user.Email, token }, Request.Scheme) ?? "";
                var outcome = await _notify.SendAsync(new OutboundMessage(
                    user.Id, user.Email, null, "EPMS BSC password reset",
                    $"You requested a password reset. Use this link within its validity window to choose a new password:\n{resetLink}\nIf you did not request this, ignore this message.",
                    "SECURITY"), HttpContext.RequestAborted);
                if (!outcome.AnyDelivered)
                {
                    // Channel not configured in this environment — log-side fallback for managed installs.
                    System.Diagnostics.Debug.WriteLine($"Password reset link for {user.Email}: {resetLink}");
                }
            }
            else if (user is not null)
            {
                string token = await _users.GeneratePasswordResetTokenAsync(user);
                string resetLink = Url.Action(nameof(ResetPassword), "Account", new { email = user.Email, token }, Request.Scheme) ?? "";
                await _notify.SendAsync(new OutboundMessage(
                    user.Id, user.Email, null, "EPMS BSC password reset",
                    $"You requested a password reset. Use this link to choose a new password:\n{resetLink}", "SECURITY"),
                    HttpContext.RequestAborted);
            }
        }
        ViewData["Confirmation"] = message;
        return View();
    }

    [HttpGet("/Account/ResetPassword")]
    public IActionResult ResetPassword(string? email = null, string? token = null)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(token))
        {
            ViewData["Error"] = "A password-reset link with email and token is required.";
        }
        ViewData["Email"] = email;
        ViewData["Token"] = token;
        return View();
    }

    [HttpPost("/Account/ResetPassword")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> ResetPassword(string email, string token, string newPassword, string confirmPassword)
    {
        ViewData["Email"] = email;
        ViewData["Token"] = token;
        if (string.IsNullOrWhiteSpace(newPassword) || newPassword != confirmPassword)
        {
            ViewData["Error"] = "Passwords must be non-empty and match.";
            return View();
        }
        var user = await _users.FindByEmailAsync(email);
        if (user is null)
        {
            ViewData["Error"] = "Invalid reset link.";
            return View();
        }
        var result = await _users.ResetPasswordAsync(user, token, newPassword);
        if (result.Succeeded)
        {
            TempData["StatusMessage"] = "Your password has been reset. Please sign in.";
            return RedirectToAction(nameof(Login));
        }
        ViewData["Error"] = string.Join(" ", result.Errors.Select(e => e.Description));
        return View();
    }

    // ---- Change password (authenticated) ----

    [HttpPost("/Account/ChangePassword")]
    [ValidateAntiForgeryToken]
    [Authorize]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> ChangePassword(string currentPassword, string newPassword, string confirmPassword)
    {
        var user = await _users.GetUserAsync(User);
        if (user is null) return Challenge();
        if (string.IsNullOrWhiteSpace(newPassword) || newPassword != confirmPassword)
        {
            TempData["StatusMessage"] = "New passwords must be non-empty and match.";
            return RedirectToAction("Mine", "Dashboard");
        }
        var result = await _users.ChangePasswordAsync(user, currentPassword, newPassword);
        TempData["StatusMessage"] = result.Succeeded
            ? "Password changed successfully."
            : string.Join(" ", result.Errors.Select(e => e.Description));
        await _signIn.RefreshSignInAsync(user);
        return RedirectToAction("Mine", "Dashboard");
    }

    // ---- Language (Phase 2 localization) ----

    [HttpGet("/Account/SetLanguage")]
    public IActionResult SetLanguage(string culture, string? returnUrl = null)
    {
        culture = culture switch { "am-ET" => "am-ET", "ar-EG" => "ar-EG", _ => "en-US" };
        Response.Cookies.Append(
            CookieRequestCultureProvider.DefaultCookieName,
            CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(culture)),
            new CookieOptions { Expires = DateTimeOffset.UtcNow.AddYears(1), IsEssential = true, SameSite = SameSiteMode.Lax });
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)) return Redirect(returnUrl);
        string? referer = Request.Headers.Referer.ToString();
        if (!string.IsNullOrEmpty(referer) && Uri.TryCreate(referer, UriKind.Absolute, out var uri) && uri.Host == Request.Host.Host)
            return Redirect(uri.PathAndQuery);
        return RedirectToAction("Mine", "Dashboard");
    }

    [HttpPost("/Account/Logout")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signIn.SignOutAsync();
        await HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
        return RedirectToAction("Login", "Account");
    }
}
