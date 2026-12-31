using Microsoft.JSInterop;

namespace Wreq.Web.Components.Shared;

public static class Browser
{
    /// <summary>Calls a function of <c>start.js</c>.</summary>
    public static async Task RunAsync(this IJSRuntime js, string function, params object?[] arguments)
    {
        try
        {
            await js.InvokeVoidAsync(function, arguments);
        }
        catch (JSDisconnectedException)
        {
            // The page was closed, so there is nothing left to do.
        }
    }

    /// <summary>Calls a function of a script that belongs to one component.</summary>
    public static async Task RunAsync(this IJSObjectReference script, string function, params object?[] arguments)
    {
        try
        {
            await script.InvokeVoidAsync(function, arguments);
        }
        catch (JSDisconnectedException)
        {
            // The page was closed, so there is nothing left to do.
        }
    }
}
