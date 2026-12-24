using ACST.WebApp;
using ACST.WebApp.Services;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.JSInterop;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// Connect to the ASP.NET Core Backend API
var isHttps = new Uri(builder.HostEnvironment.BaseAddress).Scheme == "https";
var configuredUrl = isHttps ? builder.Configuration["HttpsApiBaseUrl"] : builder.Configuration["HttpApiBaseUrl"];
var apiBaseUrl = configuredUrl ?? builder.Configuration["ApiBaseUrl"];

if (string.IsNullOrWhiteSpace(apiBaseUrl))
{
    apiBaseUrl = isHttps ? "https://localhost:7019/" : "http://localhost:5211/";
}

if (!apiBaseUrl.EndsWith("/", StringComparison.Ordinal))
{
    apiBaseUrl += "/";
}

builder.Services.AddTransient<CustomAuthorizationHandler>();

builder.Services.AddHttpClient("ChrononApi", client =>
{
    client.BaseAddress = new Uri(apiBaseUrl);
})
.AddHttpMessageHandler<CustomAuthorizationHandler>()
.AddStandardResilienceHandler(options =>
{
    // Render free cold start can take ~60s
    options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(60);
    options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(120);
    options.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(120);
    // A write that timed out may still have been saved, so never send it twice.
    options.Retry.DisableForUnsafeHttpMethods();
});

builder.Services.AddScoped(sp =>
    sp.GetRequiredService<IHttpClientFactory>().CreateClient("ChrononApi"));

// One copy for the app: IHttpClientFactory creates its handlers in a separate scope.
builder.Services.AddSingleton<AuthStateService>();
builder.Services.AddScoped<IToastService, ToastService>();

await builder.Build().RunAsync();
