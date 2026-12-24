using System;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace ACST.WebApp.Services
{
    public sealed class CustomAuthorizationHandler : DelegatingHandler
    {
        private readonly AuthStateService _authState;

        public CustomAuthorizationHandler(AuthStateService authState)
        {
            _authState = authState;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            try
            {
                // The renewal must finish even if this request is cancelled, or the new refresh token would be lost.
                var token = await _authState.GetAccessTokenAsync(async refreshToken =>
                {
                    using var refreshRequest = new HttpRequestMessage(HttpMethod.Post, new Uri(request.RequestUri!, "/api/Auth/refresh-token"))
                    {
                        Content = JsonContent.Create(new { refreshToken })
                    };
                    return await SendWithFallbackAsync(refreshRequest, CancellationToken.None);
                }, cancellationToken);

                if (!string.IsNullOrEmpty(token))
                {
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[CustomAuthorizationHandler] Warning: Could not retrieve auth session token: {ex.Message}");
            }

            return await SendWithFallbackAsync(request, cancellationToken);
        }

        private async Task<HttpResponseMessage> SendWithFallbackAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            try
            {
                return await base.SendAsync(request, cancellationToken);
            }
            catch (Exception ex)
            {
                if (cancellationToken.IsCancellationRequested || ex is TaskCanceledException || ex is OperationCanceledException)
                {
                    throw;
                }

                bool isConnectionFailure = ex is HttpRequestException httpEx &&
                    (httpEx.InnerException is SocketException || httpEx.InnerException is IOException);

                if (!isConnectionFailure)
                {
                    throw;
                }

                // Attempt fallback port if primary port is unreachable (e.g. 7019 <-> 5211)
                var originalUri = request.RequestUri;
                if (originalUri != null)
                {
                    Uri? fallbackUri = null;
                    // Only attempt secure upgrade from http to https, never downgrade https to unencrypted http
                    if (originalUri.Scheme == "http" && originalUri.Port == 5211)
                    {
                        fallbackUri = new UriBuilder(originalUri) { Scheme = "https", Port = 7019 }.Uri;
                    }

                    if (fallbackUri != null)
                    {
                        HttpRequestMessage? fallbackRequest = null;
                        try
                        {
                            Console.WriteLine($"[CustomAuthorizationHandler] Connection failed to {originalUri}. Retrying with fallback: {fallbackUri}");
                            fallbackRequest = await CloneHttpRequestMessageAsync(request);
                            fallbackRequest.RequestUri = fallbackUri;

                            return await base.SendAsync(fallbackRequest, cancellationToken);
                        }
                        catch (Exception fallbackEx)
                        {
                            Console.WriteLine($"[CustomAuthorizationHandler] Fallback connection to {fallbackUri} also failed: {fallbackEx.Message}");
                            if (fallbackRequest != null && fallbackRequest != request)
                            {
                                fallbackRequest.Dispose();
                            }
                        }
                        finally
                        {
                            request.RequestUri = originalUri;
                        }
                    }
                }

                throw;
            }
        }

        private static async Task<HttpRequestMessage> CloneHttpRequestMessageAsync(HttpRequestMessage request)
        {
            var clone = new HttpRequestMessage(request.Method, request.RequestUri)
            {
                Version = request.Version
            };

            if (request.Content != null)
            {
                var ms = new MemoryStream();
                await request.Content.CopyToAsync(ms);
                ms.Position = 0;
                clone.Content = new StreamContent(ms);

                foreach (var header in request.Content.Headers)
                {
                    clone.Content.Headers.TryAddWithoutValidation(header.Key, header.Value);
                }
            }

            foreach (var header in request.Headers)
            {
                clone.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }

            foreach (var prop in request.Options)
            {
                clone.Options.Set(new HttpRequestOptionsKey<object?>(prop.Key), prop.Value);
            }

            return clone;
        }
    }
}
