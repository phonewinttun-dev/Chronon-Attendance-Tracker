using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.JSInterop;
using ACST.WebApp.Models;

namespace ACST.WebApp.Services
{
    public sealed class AuthStateService
    {
        private readonly IJSRuntime _js;
        private const string SessionKey = "chronon_auth_session";
        private const string RoleOverrideKey = "chronon_role_override";

        private readonly SemaphoreSlim _refreshLock = new(1, 1);

        public event Action? OnChange;

        public LoginResponseDto? CurrentUser { get; private set; }
        public string ActiveRole { get; private set; } = "User";

        public bool IsLoggedIn => CurrentUser != null && !string.IsNullOrEmpty(CurrentUser.AccessToken);
        public bool IsAdmin => string.Equals(ActiveRole, "Admin", StringComparison.OrdinalIgnoreCase);
        public bool IsActualAdmin => CurrentUser != null && string.Equals(CurrentUser.RoleName, "Admin", StringComparison.OrdinalIgnoreCase);

        public AuthStateService(IJSRuntime js)
        {
            _js = js;
        }

        public async Task InitializeAsync()
        {
            try
            {
                var json = await GetStorageItemAsync(SessionKey);
                var roleOverride = await GetStorageItemAsync(RoleOverrideKey);

                if (!string.IsNullOrEmpty(json))
                {
                    CurrentUser = JsonSerializer.Deserialize<LoginResponseDto>(json);
                    if (CurrentUser != null)
                    {
                        // An expired session with a refresh token is renewed by the next API call.
                        if (IsAccessTokenExpired(CurrentUser.AccessToken) && string.IsNullOrEmpty(CurrentUser.RefreshToken))
                        {
                            CurrentUser = null;
                            ActiveRole = "User";
                            await RemoveStorageItemAsync(SessionKey);
                            await RemoveStorageItemAsync(RoleOverrideKey);
                        }
                        else
                        {
                            ActiveRole = (IsActualAdmin && !string.IsNullOrEmpty(roleOverride)) ? roleOverride : CurrentUser.RoleName;
                        }
                    }
                }
                else
                {
                    CurrentUser = null;
                    if (!string.IsNullOrEmpty(roleOverride))
                    {
                        ActiveRole = roleOverride;
                    }
                }
            }
            catch { }

            NotifyStateChanged();
        }

        public async Task SetSessionAsync(LoginResponseDto session)
        {
            CurrentUser = session;
            ActiveRole = session.RoleName;

            try
            {
                var json = JsonSerializer.Serialize(session);
                await SetStorageItemAsync(SessionKey, json);
                await RemoveStorageItemAsync(RoleOverrideKey);
            }
            catch { }

            NotifyStateChanged();
        }

        /// <summary>Returns a usable access token, renewing it first when less than a minute is left.</summary>
        public async Task<string?> GetAccessTokenAsync(Func<string, Task<HttpResponseMessage>> sendRefresh, CancellationToken cancellationToken)
        {
            CurrentUser ??= await ReadSavedSessionAsync();
            if (CurrentUser is null || !NeedsRefresh(CurrentUser))
            {
                return CurrentUser?.AccessToken;
            }

            await _refreshLock.WaitAsync(cancellationToken);
            try
            {
                if (CurrentUser is null)
                {
                    return null;
                }

                // Another request or browser tab may have renewed it already, and each refresh token works only once.
                var session = await ReadSavedSessionAsync() ?? CurrentUser;
                if (!NeedsRefresh(session))
                {
                    await ApplyRefreshedSessionAsync(session);
                    return session.AccessToken;
                }

                CurrentUser = session;
                using var response = await sendRefresh(session.RefreshToken);
                var renewed = response.IsSuccessStatusCode ? (await response.Content.ReadFromJsonAsync<ApiResult<LoginResponseDto>>(CancellationToken.None))?.Data : null;
                var isRejected = response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized;

                if (isRejected)
                {
                    // shortcut: a short wait lets another tab save the token it just renewed; use the browser's Web Locks API if tabs still get signed out.
                    await Task.Delay(TimeSpan.FromSeconds(1), CancellationToken.None);
                    var saved = await ReadSavedSessionAsync();
                    renewed = saved?.RefreshToken != session.RefreshToken ? saved : null;
                }

                if (CurrentUser?.RefreshToken != session.RefreshToken)
                {
                    // The user signed out or signed in again while waiting.
                    return CurrentUser?.AccessToken;
                }

                if (renewed is not null)
                {
                    await ApplyRefreshedSessionAsync(renewed);
                }
                else if (isRejected)
                {
                    await LogoutAsync();
                }

                return CurrentUser?.AccessToken;
            }
            finally
            {
                _refreshLock.Release();
            }
        }

        private static bool NeedsRefresh(LoginResponseDto session) =>
            !string.IsNullOrEmpty(session.RefreshToken) && IsAccessTokenExpired(session.AccessToken, TimeSpan.FromMinutes(1));

        private async Task ApplyRefreshedSessionAsync(LoginResponseDto session)
        {
            CurrentUser = session;
            var roleOverride = await GetStorageItemAsync(RoleOverrideKey);
            ActiveRole = (IsActualAdmin && !string.IsNullOrEmpty(roleOverride)) ? roleOverride : session.RoleName;
            await SetStorageItemAsync(SessionKey, JsonSerializer.Serialize(session));
            NotifyStateChanged();
        }

        private async Task<LoginResponseDto?> ReadSavedSessionAsync()
        {
            try
            {
                var json = await GetStorageItemAsync(SessionKey);
                return string.IsNullOrEmpty(json) ? null : JsonSerializer.Deserialize<LoginResponseDto>(json);
            }
            catch (JsonException)
            {
                return null;
            }
        }

        public async Task SwitchRoleAsync(string newRole)
        {
            if (!IsActualAdmin && !string.Equals(newRole, "User", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
            ActiveRole = newRole;
            try
            {
                await SetStorageItemAsync(RoleOverrideKey, newRole);
            }
            catch { }

            NotifyStateChanged();
        }

        /// <summary>Signs out in this browser and returns the refresh token, so the caller can revoke it on the server.</summary>
        public async Task<string?> LogoutAsync()
        {
            var refreshToken = (await ReadSavedSessionAsync() ?? CurrentUser)?.RefreshToken;
            CurrentUser = null;
            ActiveRole = "User";

            try
            {
                await RemoveStorageItemAsync(SessionKey);
                await RemoveStorageItemAsync(RoleOverrideKey);
            }
            catch { }

            NotifyStateChanged();
            return refreshToken;
        }

        private static bool IsAccessTokenExpired(string? accessToken, TimeSpan margin = default)
        {
            if (string.IsNullOrWhiteSpace(accessToken))
            {
                return true;
            }

            try
            {
                var parts = accessToken.Split('.');
                if (parts.Length != 3)
                {
                    return true;
                }

                var payload = parts[1]
                    .Replace('-', '+')
                    .Replace('_', '/');
                var padding = (payload.Length % 4) switch
                {
                    2 => "==",
                    3 => "=",
                    _ => string.Empty
                };
                payload += padding;

                var json = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(payload));
                using var doc = System.Text.Json.JsonDocument.Parse(json);
                if (!doc.RootElement.TryGetProperty("exp", out var expElement) || !expElement.TryGetInt64(out var expSeconds))
                {
                    return true;
                }

                var expiration = DateTimeOffset.FromUnixTimeSeconds(expSeconds).UtcDateTime;
                return expiration <= DateTime.UtcNow + margin;
            }
            catch
            {
                return true;
            }
        }

        private async Task<string?> GetStorageItemAsync(string key)
        {
            try
            {
                var val = await _js.InvokeAsync<string?>("localStorage.getItem", key);
                if (!string.IsNullOrEmpty(val)) return val;
            }
            catch { }

            try
            {
                return await _js.InvokeAsync<string?>("sessionStorage.getItem", key);
            }
            catch { }

            return null;
        }

        private async Task SetStorageItemAsync(string key, string value)
        {
            try { await _js.InvokeVoidAsync("localStorage.setItem", key, value); } catch { }
            try { await _js.InvokeVoidAsync("sessionStorage.setItem", key, value); } catch { }
        }

        private async Task RemoveStorageItemAsync(string key)
        {
            try { await _js.InvokeVoidAsync("localStorage.removeItem", key); } catch { }
            try { await _js.InvokeVoidAsync("sessionStorage.removeItem", key); } catch { }
        }

        private void NotifyStateChanged() => OnChange?.Invoke();
    }
}

