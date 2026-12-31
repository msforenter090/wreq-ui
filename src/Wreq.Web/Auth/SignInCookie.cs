using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Endpoints;
using Wreq.Web.Api;

namespace Wreq.Web.Auth;

/// <summary>
/// The one cookie of the UI. It holds the token for the API, encrypted, and no script can read it. How long a sign-in is
/// valid is a rule of the API: the cookie lasts longer, and each page that is loaded asks the API.
/// </summary>
public static class SignInCookie
{
    public const string TokenClaim = "token";
    public const string SignInPath = "/sign-in";
    public const string NextParameter = "next";

    // The longest time that browsers keep a cookie.
    private static readonly TimeSpan _lifetime = TimeSpan.FromDays(400);

    public static void AddSignInCookie(this IServiceCollection services)
    {
        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
        {
            options.Cookie.Name = "wreq-web-sign-in";
            options.Cookie.HttpOnly = true;

            // A link from another site to a page works, but no other site can send a form in the name of the user.
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            options.ExpireTimeSpan = _lifetime;
            options.LoginPath = SignInPath;
            options.ReturnUrlParameter = NextParameter;
            options.Events.OnValidatePrincipal = AskApiAsync;
        });
        services.AddAuthorization();
        services.AddCascadingAuthenticationState();
        services.AddScoped<UserSession>();
        services.AddSingleton<SignInTickets>();
    }

    public static Task SignInWithCookieAsync(this HttpContext http, string token, string name, string email)
    {
        var identity = new ClaimsIdentity(
            [new(TokenClaim, token), new(ClaimTypes.Name, name), new(ClaimTypes.Email, email)],
            CookieAuthenticationDefaults.AuthenticationScheme);

        // Persistent: it stays when the browser is closed.
        return http.SignInAsync(new ClaimsPrincipal(identity), new AuthenticationProperties { IsPersistent = true });
    }

    /// <summary>Only for a page that is being loaded, not for each picture, or for the connection of an open page.</summary>
    private static async Task AskApiAsync(CookieValidatePrincipalContext context)
    {
        var http = context.HttpContext;
        if (context.Principal?.FindFirst(TokenClaim)?.Value is not { } token || !HttpMethods.IsGet(http.Request.Method)
            || http.GetEndpoint()?.Metadata.GetMetadata<ComponentTypeMetadata>() is null)
        {
            return;
        }

        var account = await http.RequestServices.GetRequiredService<ISignInApi>().GetAccountAsync(token, http.RequestAborted);

        // When the API does not answer, the page opens and says so.
        if (account.Error?.Kind == ApiErrorKind.NotSignedIn)
        {
            context.RejectPrincipal();
            await http.SignOutAsync();
        }
    }
}
