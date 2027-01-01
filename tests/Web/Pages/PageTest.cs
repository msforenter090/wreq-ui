using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Wreq.Web.Api;
using Wreq.Web.Auth;
using Wreq.Web.History;
using Wreq.Web.Projects;

namespace Wreq.Web.Tests.Pages;

/// <summary>A page without a browser, and with an API that a test decides about.</summary>
public abstract class PageTest : BunitContext
{
    protected static ApiError NoAnswer { get; } = new(ApiErrorKind.NoAnswer, "wreq cannot be reached.");

    protected IProjectApi Projects { get; } = Substitute.For<IProjectApi>();

    protected IProjectReader Reader { get; } = Substitute.For<IProjectReader>();

    protected IItemApi Items { get; } = Substitute.For<IItemApi>();

    protected ILinkApi Links { get; } = Substitute.For<ILinkApi>();

    protected IHistoryApi Histories { get; } = Substitute.For<IHistoryApi>();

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
        Services.AddSingleton(Items);
        Services.AddSingleton(Links);
        Services.AddSingleton<IHistoryReader>(new HistoryReader(Histories));
        Services.AddSingleton(Account);
        Services.AddSingleton(SignIns);
        Services.AddSingleton(Session);
        Services.AddSingleton<TimeProvider>(Time);
        Services.AddSingleton<SignInTickets>();
        Services.AddSingleton(new ApiAddress(new Uri("http://localhost:5080/")));
    }

    /// <summary>Opens a page about a project by its address, so that links to its other views work too.</summary>
    protected IRenderedComponent<Router> OpenProject(SmallProject project, string address)
    {
        Reader.ReadAsync("SHOP", Arg.Any<CancellationToken>()).Returns(_ => project.Read());
        Go(address);
        return Render<Router>(router => router
            .Add(r => r.AppAssembly, typeof(WebApp).Assembly)
            .Add(r => r.Found, route => builder =>
            {
                builder.OpenComponent<RouteView>(0);
                builder.AddComponentParameter(1, nameof(RouteView.RouteData), route);
                builder.CloseComponent();
            }));
    }

    protected void Go(string address) => Services.GetRequiredService<NavigationManager>().NavigateTo(address);

    /// <summary>Follows a link by its words.</summary>
    protected void Follow(IRenderedComponent<Router> page, string link, string within = "") =>
        Go(page.FindAll($"{within} a").Single(a => Text(a) == link).GetAttribute("href")!);

    /// <summary>Types into the box, and nothing after it.</summary>
    protected Task SearchAsync(IRenderedComponent<Router> page, string words)
    {
        page.Find("[type=search]").Input(words);
        return WaitAsync(page, 200);
    }

    /// <summary>What has waited for the time goes on in the page, and that before anything that comes later.</summary>
    protected Task WaitAsync(IRenderedComponent<Router> page, int milliseconds)
    {
        Time.Advance(TimeSpan.FromMilliseconds(milliseconds));
        return page.InvokeAsync(() => { });
    }

    protected static IEnumerable<string> Texts(IRenderedComponent<Router> page, string selector) => page.FindAll(selector).Select(Text);

    /// <summary>The parts of an element are apart from each other, although there is no space between them in the text.</summary>
    protected static string Text(IElement element) => string.Join(
        ' ', element.GetDescendants().OfType<IText>().SelectMany(text => text.Data.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)));

    protected static void Click<T>(IRenderedComponent<T> page, string button)
        where T : IComponent => page.FindAll("button").Single(b => (b.GetAttribute("aria-label") ?? b.TextContent.Trim()) == button).Click();

    protected static void Type<T>(IRenderedComponent<T> page, string label, string text)
        where T : IComponent => page.Find($"#{Field(page, label).Id}").Input(text);

    protected static IElement Field<T>(IRenderedComponent<T> page, string label)
        where T : IComponent => page.Find("#" + page.FindAll("label").Single(l => l.TextContent.Trim() == label).GetAttribute("for"));

    /// <summary>What is said at a field.</summary>
    protected static string NoteAt<T>(IRenderedComponent<T> page, string label)
        where T : IComponent => page.Find("#" + Field(page, label).GetAttribute("aria-describedby")).TextContent;
}
