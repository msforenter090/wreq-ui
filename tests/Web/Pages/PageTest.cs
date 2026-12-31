using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Wreq.Web.Api;
using Wreq.Web.Auth;
using Wreq.Web.Projects;

namespace Wreq.Web.Tests.Pages;

/// <summary>A page without a browser, and with an API that a test decides about.</summary>
public abstract class PageTest : BunitContext
{
    protected static ApiError NoAnswer { get; } = new(ApiErrorKind.NoAnswer, "wreq cannot be reached.");

    protected IProjectApi Projects { get; } = Substitute.For<IProjectApi>();

    protected IProjectReader Reader { get; } = Substitute.For<IProjectReader>();

    protected IAccountApi Account { get; } = Substitute.For<IAccountApi>();

    protected ISignInApi SignIns { get; } = Substitute.For<ISignInApi>();

    protected UserSession Session { get; } = FakeCookie.Session();

    protected FakeTimeProvider Time { get; } = new(new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero));

    protected string Address => "/" + Services.GetRequiredService<NavigationManager>().ToBaseRelativePath(
        Services.GetRequiredService<NavigationManager>().Uri);

    protected PageTest()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Time.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("test", TimeSpan.FromHours(1), "test", "test"));
        Services.AddSingleton(Projects);
        Services.AddSingleton(Reader);
        Services.AddSingleton(Account);
        Services.AddSingleton(SignIns);
        Services.AddSingleton(Session);
        Services.AddSingleton<TimeProvider>(Time);
        Services.AddSingleton<SignInTickets>();
        Services.AddSingleton(new ApiAddress(new Uri("http://localhost:5080/")));
    }

    protected static void Click<T>(IRenderedComponent<T> page, string button)
        where T : IComponent => page.FindAll("button").Single(b => (b.GetAttribute("aria-label") ?? b.TextContent.Trim()) == button).Click();

    protected static void Type<T>(IRenderedComponent<T> page, string label, string text)
        where T : IComponent => page.Find($"#{Field(page, label).Id}").Input(text);

    protected static AngleSharp.Dom.IElement Field<T>(IRenderedComponent<T> page, string label)
        where T : IComponent => page.Find("#" + page.FindAll("label").Single(l => l.TextContent.Trim() == label).GetAttribute("for"));

    /// <summary>What is said at a field.</summary>
    protected static string NoteAt<T>(IRenderedComponent<T> page, string label)
        where T : IComponent => page.Find("#" + Field(page, label).GetAttribute("aria-describedby")).TextContent;
}
