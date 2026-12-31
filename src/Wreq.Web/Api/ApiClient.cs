using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Wreq.Web.Api;

/// <summary>Sends requests to the API and reads its answers. Knows nothing about who is signed in: see <see cref="ApiConnection"/>.</summary>
public sealed class ApiClient(HttpClient http, ILogger<ApiClient> logger)
{
    // An answer that lacks something is an error here, not a page with holes. Something new in it is fine.
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    private static readonly ApiError _notUnderstood = new(
        ApiErrorKind.NoAnswer, "wreq gave an answer that this page does not understand. The API and the UI may not belong together.");

    public async Task<ApiResult<T>> SendAsync<T>(HttpMethod method, string path, string? token, object? body, CancellationToken ct)
    {
        try
        {
            using var response = await SendAsync(method, path, token, body, HttpCompletionOption.ResponseContentRead, ct);
            if (!response.IsSuccessStatusCode)
            {
                return await ReadErrorAsync(response, ct);
            }

            // An answer without content is asked for as an object that nobody looks at.
            return response.StatusCode == HttpStatusCode.NoContent && typeof(T) == typeof(Nothing)
                ? (T)(object)Nothing.AtAll
                : (await response.Content.ReadFromJsonAsync<T>(_json, ct))!;
        }
        catch (HttpRequestException e)
        {
            logger.LogWarning("{Method} {Path}: the API cannot be reached. {Reason}", method, path, e.Message);
            return new ApiError(ApiErrorKind.NoAnswer, $"wreq cannot be reached at {http.BaseAddress}. Is it running?");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning("{Method} {Path}: no answer after {Seconds} seconds", method, path, http.Timeout.TotalSeconds);
            return new ApiError(ApiErrorKind.NoAnswer, $"wreq did not answer within {http.Timeout.TotalSeconds:0} seconds.");
        }
        catch (JsonException e)
        {
            logger.LogError(e, "{Method} {Path}: the answer cannot be read", method, path);
            return _notUnderstood;
        }
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method, string path, string? token, object? body, HttpCompletionOption completion, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = token is null ? null : new AuthenticationHeaderValue("Bearer", token);
        request.Content = body is null ? null : JsonContent.Create(body, body.GetType(), options: _json);
        return await http.SendAsync(request, completion, ct);
    }

    private async Task<ApiError> ReadErrorAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var status = response.StatusCode;
        if (response.Content.Headers.ContentType?.MediaType != "application/problem+json")
        {
            logger.LogError("{Request}: unexpected answer {Status}", response.RequestMessage?.RequestUri?.AbsolutePath, (int)status);
            return _notUnderstood;
        }

        var problem = await response.Content.ReadFromJsonAsync<Problem>(_json, ct);
        var message = problem?.Detail ?? problem?.Title ?? $"wreq answered with the status {(int)status}.";
        var kind = status switch
        {
            HttpStatusCode.Unauthorized => ApiErrorKind.NotSignedIn,
            HttpStatusCode.NotFound => ApiErrorKind.NotFound,
            >= HttpStatusCode.InternalServerError => ApiErrorKind.NoAnswer,
            _ => ApiErrorKind.Refused,
        };
        return new ApiError(kind, message, problem?.Code, problem?.Errors);
    }

    private sealed record Problem(
        string? Title = null, string? Detail = null, string? Code = null, IReadOnlyDictionary<string, string[]>? Errors = null);
}

/// <summary>What is read from an answer without content.</summary>
public sealed record Nothing
{
    public static Nothing AtAll { get; } = new();
}
