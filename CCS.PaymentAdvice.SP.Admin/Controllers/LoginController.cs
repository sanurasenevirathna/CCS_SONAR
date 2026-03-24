using System.Security.Claims;
using CCS.PaymentAdvice.SP.Admin.Models;
using CCS.PaymentAdvice.SP.Admin.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CCS.PaymentAdvice.SP.Admin.Controllers;

[AllowAnonymous]
public class LoginController : Controller
{
    private readonly IAdminAuthService _authService;
    private readonly IAdminCredentialService _credentialService;
    private readonly IRoleService _roleService;
    private readonly ILogger<LoginController> _logger;

    public LoginController(IAdminAuthService authService, IAdminCredentialService credentialService, IRoleService roleService, ILogger<LoginController> logger)
    {
        _authService = authService;
        _credentialService = credentialService;
        _roleService = roleService;
        _logger = logger;
    }

    [HttpGet("/Login")]
    public IActionResult Index(string? returnUrl = null)
    {
        if (User.Identity is { IsAuthenticated: true })
        {
            return RedirectToLocal(returnUrl);
        }
        ViewData["ReturnUrl"] = returnUrl;
        return View();
    }

    [HttpPost("/Login")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(LoginViewModel model, string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;

        if (!ModelState.IsValid)
            return View(model);

        var authResult = await _authService.ValidateUserAsync(
            model.Username,
            model.Password,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString());

        if (!authResult.IsValid || !authResult.IsActive)
        {
            _logger.LogWarning("Failed login attempt for user '{Username}'", model.Username);
            ModelState.AddModelError(string.Empty, authResult.Message);
            return View(model);
        }

        var normalizedUsername = model.Username.Trim().ToLowerInvariant();

        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.Name, normalizedUsername),
            new Claim(ClaimTypes.NameIdentifier, normalizedUsername),
            new Claim(ClaimTypes.Role, authResult.Role),
            new Claim("UserId", authResult.UserId.ToString())
        };

        if (authResult.RoleId.HasValue)
            claims.Add(new Claim("RoleId", authResult.RoleId.Value.ToString()));

        // Add feature claims for RBAC sidebar
        try
        {
            var features = await _roleService.GetUserFeaturesAsync(normalizedUsername);
            foreach (var feature in features)
                claims.Add(new Claim("Feature", feature.FeatureName));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load features for user '{Username}', proceeding without RBAC", model.Username);
        }

        var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);

        var authProperties = new AuthenticationProperties
        {
            IsPersistent = model.RememberMe,
            ExpiresUtc = model.RememberMe ? DateTimeOffset.UtcNow.AddDays(7) : null
        };

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(claimsIdentity),
            authProperties);

        _logger.LogInformation("User '{Username}' logged in with role '{Role}'", model.Username, authResult.Role);
        await _authService.UpdateLastLoginAsync(
            model.Username,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString());

        return RedirectToLocal(returnUrl);
    }

    [HttpGet("/ForgotPassword")]
    public IActionResult ForgotPassword()
    {
        return View(new ForgotPasswordViewModel());
    }

    [HttpPost("/ForgotPassword")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var result = await _credentialService.RequestPasswordResetAsync(
            model.LoginId,
            BuildPortalBaseUrl(),
            "SELF",
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString());

        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(ForgotPassword));
    }

    [HttpGet("/Reset")]
    public async Task<IActionResult> Reset(string token)
    {
        var validation = await _credentialService.ValidateResetTokenAsync(token ?? string.Empty);
        return View(new ResetPasswordViewModel
        {
            Token = token ?? string.Empty,
            TokenIsValid = validation.IsValid,
            TokenMessage = validation.Message,
            Username = validation.Username,
            Email = validation.Email
        });
    }

    [HttpPost("/Reset")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reset(ResetPasswordViewModel model)
    {
        var validation = await _credentialService.ValidateResetTokenAsync(model.Token);
        model.TokenIsValid = validation.IsValid;
        model.TokenMessage = validation.Message;
        model.Username = validation.Username;
        model.Email = validation.Email;

        if (!model.TokenIsValid)
        {
            ModelState.AddModelError(string.Empty, validation.Message);
            return View(model);
        }

        if (!ModelState.IsValid)
            return View(model);

        var hasher = new Microsoft.AspNetCore.Identity.PasswordHasher<object>();
        var passwordHash = hasher.HashPassword(null!, model.Password);

        var result = await _credentialService.ResetPasswordAsync(model.Token, passwordHash);
        if (!result.Success)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            return View(model);
        }

        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("/Logout")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        _logger.LogInformation("User logged out");
        return RedirectToAction("Index", "Login");
    }

    private IActionResult RedirectToLocal(string? returnUrl)
    {
        if (Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }
        else
        {
            return RedirectToAction(nameof(HomeController.Index), "Home");
        }
    }

    private string BuildPortalBaseUrl()
    {
        return $"{Request.Scheme}://{Request.Host}{Request.PathBase}";
    }
}
