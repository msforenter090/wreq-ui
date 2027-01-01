using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics;
using Wreq.Web.Api;
using Wreq.Web.Auth;
using Wreq.Web.Components;
using Wreq.Web.History;
using Wreq.Web.Projects;

namespace Wreq.Web;

/// <summary>Puts the parts together.</summary>
public static class WebApp
{
    private const string DefaultUrl = "http://localhost:5090";

    /// <summary>How long a request to the API may take (REQ-31).</summary>
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(15);

    /// <summary>
    /// The browser sends a text in one message, and ends the connection when it is too long. A text can have 900 KB (REQ-26),
    /// and needs more on its way, because each line end and quotation mark is written with two characters.
    /// </summary>
    private const int MaxMessageBytes = 2 * 1024 * 1024;

    public static WebApplication Create(string[] args)
    {
        // The settings are beside the program. "dotnet run" starts it in the folder of its source, where they are too.
        var folder = File.Exists("appsettings.json") ? Directory.GetCurrentDirectory() : AppContext.BaseDirectory;
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, ContentRootPath = folder });
        if (string.IsNullOrEmpty(builder.Configuration[WebHostDefaults.ServerUrlsKey]))
        {
            builder.WebHost.UseUrls(DefaultUrl);
        }

        AddServices(builder);
        var app = builder.Build();
        Use(app);
        return app;
    }

    private static void AddServices(WebApplicationBuilder builder)
    {
        var services = builder.Services;
        services.AddSingleton(TimeProvider.System);

        // With the name, a sign-in stays valid when the program is moved to another folder.
        services.AddDataProtection().SetApplicationName("Wreq.Web");
        services.AddSignInCookie();

        var api = ApiAddress.Read(builder.Configuration);
        services.AddSingleton(api);
        services.AddHttpClient<ApiClient>(client =>
        {
            client.BaseAddress = api.BaseUrl;
            client.Timeout = _patience;
        });
        services.AddScoped<ApiConnection>();
        services.AddScoped<ISignInApi, SignInApi>();
        services.AddScoped<IAccountApi, AccountApi>();
        services.AddScoped<IProjectApi, ProjectApi>();
        services.AddScoped<IItemApi, ItemApi>();
        services.AddScoped<ILinkApi, LinkApi>();
        services.AddScoped<IProjectReader, ProjectReader>();
        services.AddScoped<IHistoryApi, HistoryApi>();
        services.AddScoped<IHistoryReader, HistoryReader>();

        services.AddRazorComponents().AddInteractiveServerComponents()
            .AddHubOptions(options => options.MaximumReceiveMessageSize = MaxMessageBytes);
    }

    private static void Use(WebApplication app)
    {
        app.UseExceptionHandler("/error", createScopeForErrors: true);
        app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
        app.Use(AnswerOthersPlainly);
        app.Use(AddSafetyHeaders);

        // After the two pages for failures: they are also run through what follows here.
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapStaticAssets();
        app.MapSignInEndpoints();
        app.MapRazorComponents<App>().AddInteractiveServerRenderMode(options => options.ContentSecurityFrameAncestorsPolicy = null);
    }

    /// <summary>The page for unknown addresses is for people who open one. What a page sends gets only the status.</summary>
    private static Task AnswerOthersPlainly(HttpContext http, RequestDelegate next)
    {
        if (!HttpMethods.IsGet(http.Request.Method) && http.Features.Get<IStatusCodePagesFeature>() is { } pages)
        {
            pages.Enabled = false;
        }

        return next(http);
    }

    /// <summary>
    /// The browser loads everything from this server and nothing from elsewhere (REQ-32), and runs only the scripts that are
    /// files of the UI. So a script that somebody smuggles into a text does nothing.
    /// </summary>
    private static Task AddSafetyHeaders(HttpContext http, RequestDelegate next)
    {
        var headers = http.Response.Headers;
        headers.ContentSecurityPolicy =
            "default-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; object-src 'none'; base-uri 'self'; "
            + "form-action 'self'; frame-ancestors 'none'";
        headers.XContentTypeOptions = "nosniff";
        headers["Referrer-Policy"] = "same-origin";
        return next(http);
    }
}
