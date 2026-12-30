using System.Security.Claims;
using Bunit;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using NSubstitute;
using Wreq.Web.Api;
using Wreq.Web.Session;

namespace Wreq.Web.Tests;

/// <summary>Pages and requests of somebody who has signed in.</summary>
internal static class SignedIn
{
    public const string Email = "ana@example.com";

    public static readonly User Ana = new(Guid.Parse("00000000-0000-4000-8000-0000000000aa"), "Ana Author");

    /// <summary>What every page needs besides the API. The browser takes a new cookie whenever it is offered one.</summary>
    public static void AddSignedInUser(this BunitContext context)
    {
        context.Services.AddSingleton<AuthenticationStateProvider>(new FixedUser("old-token"));
        context.Services.AddSingleton(Substitute.For<AntiforgeryStateProvider>());
        context.Services.AddSingleton(TimeProvider.System);
        context.Services.AddSingleton<SignInHandover>();
        context.Services.AddSingleton<ApiSession>();
        context.JSInterop.SetupVoid("fetch", _ => true).SetVoidResult();
    }

    public static ApiSession Session(string token = "old-token", IJSRuntime? js = null, SignInHandover? handover = null) =>
        new(new FixedUser(token), handover ?? new SignInHandover(TimeProvider.System), js ?? Substitute.For<IJSRuntime>());

    private sealed class FixedUser(string token) : AuthenticationStateProvider
    {
        private readonly ClaimsPrincipal _user = new SignIn(token, Ana).ToPrincipal(Email);

        public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(new AuthenticationState(_user));
    }
}
