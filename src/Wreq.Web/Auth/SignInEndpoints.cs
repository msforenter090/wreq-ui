using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.HttpResults;
using Wreq.Web.Api;

namespace Wreq.Web.Auth;

/// <summary>What an open page cannot do itself, because only the answer to a request can change a cookie.</summary>
public static class SignInEndpoints
{
    public const string SignOutPath = "/sign-out";
    public const string RenewPath = "/sign-in/renew";
    public const string TicketHeader = "Wreq-Ticket";

    /// <summary>Tells the sign-in page that the sign-in could not be ended in the API.</summary>
    public const string OnlyHereParameter = "only-here";

    public static void MapSignInEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("").AllowAnonymous().AddEndpointFilter(RefuseOtherSitesAsync);
        group.MapPost(SignOutPath, SignOutAsync);
        group.MapPost(RenewPath, RenewAsync);
    }

    private static async Task<RedirectHttpResult> SignOutAsync(HttpContext http, ISignInApi api)
    {
        var isEnded = true;
        if (http.User.FindFirst(SignInCookie.TokenClaim)?.Value is { } token)
        {
            var result = await api.SignOutAsync(token, http.RequestAborted);
            isEnded = result.Error?.Kind != ApiErrorKind.NoAnswer;
        }

        await http.SignOutAsync();
        return TypedResults.LocalRedirect(isEnded ? SignInCookie.SignInPath : $"{SignInCookie.SignInPath}?{OnlyHereParameter}=true");
    }

    private static async Task<Results<NoContent, BadRequest>> RenewAsync(HttpContext http, SignInTickets tickets)
    {
        if (tickets.Take(http.Request.Headers[TicketHeader].ToString()) is not { } signIn)
        {
            return TypedResults.BadRequest();
        }

        await http.SignInWithCookieAsync(signIn.Token, signIn.Name, signIn.Email);
        return TypedResults.NoContent();
    }

    private static async ValueTask<object?> RefuseOtherSitesAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        var check = await http.RequestServices.GetRequiredService<ICsrfProtection>().ValidateAsync(http);
        return check.IsAllowed ? await next(context) : TypedResults.BadRequest();
    }
}
