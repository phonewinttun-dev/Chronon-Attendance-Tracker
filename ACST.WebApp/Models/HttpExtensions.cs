using System.Net;
using System.Net.Http.Json;
using ACST.Shared;

namespace ACST.WebApp.Models;

public static class HttpExtensions
{
    public static async Task<PagedResult<T>?> GetPagedResultAsync<T>(
        this HttpClient http,
        string requestUri,
        CancellationToken cancellationToken = default)
    {
        var envelope = await http.GetFromJsonAsync<ApiResult<PagedResult<T>>>(requestUri, cancellationToken);
        if (envelope is null)
        {
            return null;
        }

        if (!envelope.IsSuccess)
        {
            return PagedResult<T>.Failure(envelope.Message);
        }

        return envelope.Data;
    }

    public static async Task<string> GetFriendlyErrorMessageAsync(this HttpResponseMessage response, string defaultPrefix)
    {
        try
        {
            var errorResult = await response.Content.ReadFromJsonAsync<ApiResult>();
            if (errorResult is not null && !string.IsNullOrEmpty(errorResult.Message))
            {
                return $"{defaultPrefix}: {errorResult.Message}";
            }
        }
        catch
        {
            // Ignore parse exception and fallback
        }

        var reason = response.ReasonPhrase;
        if (string.IsNullOrEmpty(reason))
        {
            reason = response.StatusCode switch
            {
                HttpStatusCode.BadRequest => "Bad Request",
                HttpStatusCode.Unauthorized => "Unauthorized",
                HttpStatusCode.Forbidden => "Forbidden",
                HttpStatusCode.NotFound => "Not Found",
                HttpStatusCode.Conflict => "Conflict",
                HttpStatusCode.InternalServerError => "Internal Server Error",
                _ => response.StatusCode.ToString()
            };
        }
        return $"{defaultPrefix}: {reason} ({(int)response.StatusCode})";
    }

    public static string GetFriendlyErrorMessage(this Exception ex, string defaultPrefix)
    {
        if (ex is HttpRequestException { StatusCode: { } statusCode })
        {
            return $"{defaultPrefix}: {statusCode} ({(int)statusCode})";
        }

        var msg = ex.Message;
        if (msg.Contains("net_http_message_not_success_statuscode_reason"))
        {
            var parts = msg.Split(',');
            if (parts.Length >= 3)
            {
                return $"{defaultPrefix}: {parts[2].Trim()} ({parts[1].Trim()})";
            }
            return $"{defaultPrefix}: Bad Request (400)";
        }

        return $"{defaultPrefix}: {msg}";
    }
}
