using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Portfolio.Models;
using Portfolio.Services;

namespace Portfolio.Controllers;

public class AccountController : Controller
{
    private readonly EditorOptions _opt;
    private readonly PasswordService _passwords;
    private readonly LoginAttemptTracker _tracker;

    public AccountController(IOptions<EditorOptions> opt, PasswordService passwords, LoginAttemptTracker tracker)
    {
        _opt = opt.Value;
        _passwords = passwords;
        _tracker = tracker;
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Home");
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var key = model.Username.Trim().ToLowerInvariant();
        if (_tracker.IsLocked(key, out var remaining))
        {
            var minutes = (int)Math.Ceiling(remaining.TotalMinutes);
            ModelState.AddModelError("", $"Too many failed attempts. Please try again in {minutes} minute(s).");
            return View(model);
        }

        var userOk = string.Equals(model.Username.Trim(), _opt.Username, StringComparison.OrdinalIgnoreCase);
        var passOk = _passwords.Verify(model.Password, _opt.PasswordHash);

        if (!(userOk && passOk))
        {
            _tracker.Fail(key, _opt.MaxFailedAttempts, TimeSpan.FromMinutes(_opt.LockoutMinutes));
            ModelState.AddModelError("", "Invalid username or password.");
            model.Password = "";
            return View(model);
        }

        _tracker.Success(key);
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.Name, _opt.Username),
            new Claim(ClaimTypes.Role, "Editor")
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = model.RememberMe });

        TempData["Success"] = "Signed in. You can now add, edit and delete content.";
        if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
            return LocalRedirect(model.ReturnUrl);
        return RedirectToAction("Index", "Home");
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        TempData["Success"] = "You are signed out.";
        return RedirectToAction("Index", "Home");
    }
}