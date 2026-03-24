using System.Security.Claims;

namespace CCS.PaymentAdvice.SP.Admin.Extensions;

public static class ClaimsPrincipalExtensions
{
    public static bool HasFeature(this ClaimsPrincipal? principal, string featureName)
    {
        if (principal?.Identity?.IsAuthenticated != true || string.IsNullOrWhiteSpace(featureName))
        {
            return false;
        }

        return principal.Claims.Any(c =>
            string.Equals(c.Type, "Feature", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(c.Value, featureName, StringComparison.OrdinalIgnoreCase));
    }

    public static bool HasAnyFeature(this ClaimsPrincipal? principal, params string[] featureNames)
    {
        if (featureNames == null || featureNames.Length == 0)
        {
            return false;
        }

        return featureNames.Any(featureName => principal.HasFeature(featureName));
    }

    /// <summary>
    /// Safely resolves the name/identity of the authenticated user to stamp into the Audit Logs.
    /// </summary>
    public static string GetActorName(this ClaimsPrincipal? principal)
    {
        if (principal?.Identity?.IsAuthenticated != true)
        {
            return "SYSTEM";
        }

        var nameIdentifier = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!string.IsNullOrWhiteSpace(nameIdentifier))
            return nameIdentifier;

        var name = principal.FindFirst(ClaimTypes.Name)?.Value;
        if (!string.IsNullOrWhiteSpace(name))
            return name;

        return "UnknownAdmin";
    }
}
