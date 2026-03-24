using System.Security.Claims;

namespace CCS.PaymentAdvice.SP.Api.Extensions;

public static class ClaimsPrincipalExtensions
{
    /// <summary>
    /// Safely resolves the name/identity of the authenticated user.
    /// Prefers the "Username" or "Name" claims, falling back to "SYSTEM" if unavailable or unauthenticated.
    /// This is used to hydrate Audit records with real identity.
    /// </summary>
    public static string GetActorName(this ClaimsPrincipal? principal)
    {
        if (principal?.Identity?.IsAuthenticated != true)
        {
            return "SYSTEM";
        }

        // 1. Try "sub" commonly used for username/id in JWT
        var sub = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value
                  ?? principal.FindFirst("sub")?.Value;
        
        if (!string.IsNullOrWhiteSpace(sub))
            return sub;

        // 2. Try explicit "username" claim
        var username = principal.FindFirst("username")?.Value;
        if (!string.IsNullOrWhiteSpace(username))
            return username;

        // 3. Try standard Name claim
        var name = principal.FindFirst(ClaimTypes.Name)?.Value
                   ?? principal.FindFirst("name")?.Value;
                   
        if (!string.IsNullOrWhiteSpace(name))
            return name;

        // 4. Fallback if something is very wrong with the token
        return "AuthenticatedUserUnknown";
    }
}
