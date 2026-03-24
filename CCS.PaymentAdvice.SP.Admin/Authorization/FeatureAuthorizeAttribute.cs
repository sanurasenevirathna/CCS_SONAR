using CCS.PaymentAdvice.SP.Admin.Extensions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CCS.PaymentAdvice.SP.Admin.Authorization;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true, Inherited = true)]
public sealed class FeatureAuthorizeAttribute : Attribute, IAsyncAuthorizationFilter
{
    private readonly string[] _featureNames;

    public FeatureAuthorizeAttribute(params string[] featureNames)
    {
        _featureNames = featureNames ?? Array.Empty<string>();
    }

    public Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var user = context.HttpContext.User;

        if (user.Identity?.IsAuthenticated != true)
        {
            context.Result = new ChallengeResult();
            return Task.CompletedTask;
        }

        if (_featureNames.Length == 0 || user.HasAnyFeature(_featureNames))
            return Task.CompletedTask;

        context.Result = new RedirectToActionResult("AccessDenied", "Home", null);
        return Task.CompletedTask;
    }
}
