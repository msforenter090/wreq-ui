using Wreq.Web.Api;
using Wreq.Web.Components;
using Wreq.Web.Session;

var builder = WebApplication.CreateBuilder(args);

// What is typed reaches the server in one message per field, and the default limit of 32 KB is less than a long document.
builder.Services.AddRazorComponents().AddInteractiveServerComponents()
    .AddHubOptions(options => options.MaximumReceiveMessageSize = 2 * 1024 * 1024);
builder.Services.AddUserSession();
builder.Services.AddHttpClient<IWreqApi, WreqApi>(client =>
{
    var baseUrl = builder.Configuration["WreqApi:BaseUrl"] ?? throw new InvalidOperationException("Set WreqApi:BaseUrl.");
    client.BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(15);
});

var app = builder.Build();

app.UseStatusCodePagesWithReExecute("/not-found");
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();
app.MapStaticAssets().AllowAnonymous(); // the sign-in page needs its styles
app.MapUserSession();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

app.Run();
