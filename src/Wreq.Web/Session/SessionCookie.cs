using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wreq.Web.Api;

namespace Wreq.Web.Session;

/// <summary>
/// The browser gets one cookie, encrypted and hidden from scripts, with the name of the user and the token for the API.
/// Every page needs it; without it the browser is sent to the sign-in page.
/// </summary>
public static class SessionCookie
{
    public const string RenewPath = "/sign-in/renew";

    private const string Token = "wreq.token";

    /// <summary>As long as a sign-in lasts in the API after its last use.</summary>
    private static readonly TimeSpan Lasts = TimeSpan.FromDays(14);

    public static void AddUserSession(this IServiceCollection services)
    {
        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
        {
            options.Cookie.Name = "wreq-ui";
            options.LoginPath = "/sign-in";
            options.ExpireTimeSpan = Lasts;
            options.SlidingExpiration = true;
        });
        services.AddAuthorizationBuilder().SetFallbackPolicy(
            new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<SignInHandover>();
        services.AddScoped<ApiSession>();
    }

    public static void MapUserSession(this IEndpointRouteBuilder app)
    {
        app.MapPost("/sign-out", async (HttpContext http, IAntiforgery antiforgery, IWreqApi api) =>
        {
            if (!await antiforgery.IsRequestValidAsync(http))
            {
                return Refused();
            }

            if (TokenOf(http.User) is { } token)
            {
                try
                {
                    await api.SignOutAsync(token);
                }
                catch (WreqApiException)
                {
                    // The sign-in has ended already, or the API does not answer. This browser forgets it in any case.
                }

                await http.SignOutAsync();
            }

            return Results.LocalRedirect("/sign-in");
        }).AllowAnonymous(); // it may have been done in another tab

        // Called by a page that has signed in again, see ApiSession; its old cookie may have run out. Other sites cannot call it,
        // because browsers do not let them send JSON here.
        app.MapPost(RenewPath, async (Renewal renewal, HttpContext http, SignInHandover handover) =>
        {
            if (handover.Take(renewal.Code) is not { } user)
            {
                return Refused();
            }

            await http.SetSessionAsync(user);
            return Results.NoContent();
        }).AllowAnonymous().WithMetadata(new RequestSizeLimitAttribute(1024));
    }

    /// <summary>Kept when the browser is closed, until it was not used for 14 days.</summary>
    public static Task SetSessionAsync(this HttpContext http, ClaimsPrincipal user) =>
        http.SignInAsync(user, new AuthenticationProperties { IsPersistent = true });

    // The id ties the forms of a page to the user. Without it that would be all claims, and no form of an open page would work
    // any more after signing in again, which changes the token.
    public static ClaimsPrincipal ToPrincipal(this SignIn signIn, string email) => new(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, signIn.User.Id.ToString()),
            new Claim(ClaimTypes.Name, signIn.User.Name),
            new Claim(ClaimTypes.Email, email),
            new Claim(Token, signIn.Token),
        ],
        CookieAuthenticationDefaults.AuthenticationScheme));

    // With a text, or the "page not found" page would be shown for it.
    private static IResult Refused() => Results.Text("This request is not valid any more. Go back and try again.", statusCode: StatusCodes.Status400BadRequest);

    public static string? TokenOf(ClaimsPrincipal user) => user.FindFirstValue(Token);

    /// <summary>The address to go to after signing in, but only within this site: a link could name any other one.</summary>
    public static string LocalAddress(string? address) =>
        address is ['/', ..] and not ['/', '/' or '\\', ..] && !address.Any(char.IsControl) ? address : "/";
}

/// <param name="Code">From <see cref="SignInHandover"/>.</param>
public sealed record Renewal(string Code);
