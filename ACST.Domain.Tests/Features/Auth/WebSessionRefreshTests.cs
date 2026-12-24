using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ACST.WebApp.Models;
using ACST.WebApp.Services;
using Microsoft.JSInterop;
using Xunit;

namespace ACST.Domain.Tests.Features.Auth;

public class WebSessionRefreshTests
{
    private const string SessionKey = "chronon_auth_session";
    private readonly FakeStorage _storage = new();
    private readonly FakeApi _api = new();
    private readonly AuthStateService _authState;
    private readonly HttpClient _http;

    public WebSessionRefreshTests()
    {
        _authState = new AuthStateService(_storage);
        _http = new HttpClient(new CustomAuthorizationHandler(_authState) { InnerHandler = _api }) { BaseAddress = new Uri("https://api.test/") };
    }

    private static LoginResponseDto Session(string refreshToken, int minutesLeft, string role = "User")
    {
        var payload = JsonSerializer.Serialize(new { exp = DateTimeOffset.UtcNow.AddMinutes(minutesLeft).ToUnixTimeSeconds(), id = refreshToken });
        return new LoginResponseDto { AccessToken = $"h.{Convert.ToBase64String(Encoding.UTF8.GetBytes(payload))}.s", RefreshToken = refreshToken, RoleName = role };
    }

    private void Save(LoginResponseDto session) => _storage.Items[SessionKey] = JsonSerializer.Serialize(session);

    private LoginResponseDto Saved() => JsonSerializer.Deserialize<LoginResponseDto>(_storage.Items[SessionKey])!;

    [Fact]
    [Trait("Category", "positive")]
    public async Task ParallelRequests_ExpiredToken_RefreshOnceAndUseNewToken()
    {
        // Arrange
        Save(Session("old", -5, "Admin"));
        _storage.Items["chronon_role_override"] = "User";
        await _authState.InitializeAsync();
        var renewed = Session("new", 45, "Admin");
        _api.OnRefresh = () => Ok(renewed);

        // Act
        await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => _http.GetAsync("api/Semesters")));

        // Assert
        Assert.Equal(1, _api.RefreshCount);
        Assert.Equal(10, _api.Tokens.Count);
        Assert.All(_api.Tokens, token => Assert.Equal(renewed.AccessToken, token));
        Assert.Equal("new", Saved().RefreshToken);
        Assert.Equal("User", _authState.ActiveRole);
    }

    [Fact]
    [Trait("Category", "positive")]
    public async Task Request_FreshToken_DoesNotRefresh()
    {
        // Arrange
        Save(Session("old", 45));

        // Act
        await _http.GetAsync("api/Semesters");

        // Assert
        Assert.Equal(0, _api.RefreshCount);
    }

    [Fact]
    [Trait("Category", "negative")]
    [Trait("Category", "security")]
    public async Task Request_RefreshRejected_SignsOut()
    {
        // Arrange
        Save(Session("old", -5));
        _api.OnRefresh = () => new HttpResponseMessage(HttpStatusCode.BadRequest);

        // Act
        await _http.GetAsync("api/Semesters");

        // Assert
        Assert.False(_authState.IsLoggedIn);
        Assert.False(_storage.Items.ContainsKey(SessionKey));
    }

    [Theory]
    [Trait("Category", "negative")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Request_ServerUnavailable_KeepsSession(bool isNetworkFailure)
    {
        // Arrange
        Save(Session("old", -5));
        _api.OnRefresh = () => isNetworkFailure ? throw new HttpRequestException("offline") : new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);

        // Act
        await _http.GetAsync("api/Semesters");

        // Assert
        Assert.True(_authState.IsLoggedIn);
        Assert.Equal("old", Saved().RefreshToken);
    }

    [Fact]
    [Trait("Category", "positive")]
    public async Task Request_AnotherTabUsedTheTokenFirst_AdoptsItsSession()
    {
        // Arrange
        Save(Session("old", -5));
        var otherTab = Session("other-tab", 45);
        _api.OnRefresh = () =>
        {
            Save(otherTab);
            return new HttpResponseMessage(HttpStatusCode.BadRequest);
        };

        // Act
        await _http.GetAsync("api/Semesters");

        // Assert
        Assert.Equal(otherTab.AccessToken, Assert.Single(_api.Tokens));
        Assert.True(_authState.IsLoggedIn);
    }

    [Fact]
    [Trait("Category", "negative")]
    [Trait("Category", "security")]
    public async Task Logout_WhileRefreshing_DoesNotSignBackIn()
    {
        // Arrange
        Save(Session("old", -5));
        string? revoked = null;
        _api.OnRefresh = () =>
        {
            revoked = _authState.LogoutAsync().GetAwaiter().GetResult();
            return Ok(Session("new", 45));
        };

        // Act
        await _http.GetAsync("api/Semesters");

        // Assert
        Assert.Equal("old", revoked);
        Assert.False(_authState.IsLoggedIn);
        Assert.False(_storage.Items.ContainsKey(SessionKey));
        Assert.Null(Assert.Single(_api.Tokens));
    }

    private static HttpResponseMessage Ok(LoginResponseDto session) =>
        new(HttpStatusCode.OK) { Content = JsonContent.Create(new { isSuccess = true, data = session }) };

    private sealed class FakeApi : HttpMessageHandler
    {
        public Func<HttpResponseMessage> OnRefresh { get; set; } = () => throw new InvalidOperationException("Unexpected refresh.");
        public int RefreshCount { get; private set; }
        public List<string?> Tokens { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.AbsolutePath == "/api/Auth/refresh-token")
            {
                RefreshCount++;
                await Task.Delay(50, cancellationToken);
                return OnRefresh();
            }

            lock (Tokens)
            {
                Tokens.Add(request.Headers.Authorization?.Parameter);
            }

            return new HttpResponseMessage(HttpStatusCode.OK);
        }
    }

    private sealed class FakeStorage : IJSRuntime
    {
        public Dictionary<string, string> Items { get; } = [];

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            var key = (string)args![0]!;
            if (identifier == "localStorage.setItem")
            {
                Items[key] = (string)args[1]!;
            }
            else if (identifier == "localStorage.removeItem")
            {
                Items.Remove(key);
            }

            var value = identifier == "localStorage.getItem" ? Items.GetValueOrDefault(key) : null;
            return ValueTask.FromResult((TValue)(object?)value!);
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => InvokeAsync<TValue>(identifier, args);
    }
}
