using System.Reflection;
using System.Text;
using System.Threading.RateLimiting;
using ACST.Api.Extensions;
using ACST.Api.Middleware;
using ACST.Domain.Features;
using ACST.Shared;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Scalar.AspNetCore;
using Serilog;

var assemblyName = Assembly.GetEntryAssembly()?.GetName().Name ?? "ACST.Api";

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .WriteTo.Console()
    .WriteTo.File($"logs/{assemblyName}.log", rollingInterval: RollingInterval.Hour)
    .CreateLogger();

try
{
    Log.Information("[ACST.Api] Main => Starting application");

    var builder = WebApplication.CreateBuilder(args);
    builder.AddStageConfig();
    builder.Configuration.AddUserSecrets<Program>(optional: true);
    // The last source wins, so hosting settings must come after the Config files.
    builder.Configuration.AddEnvironmentVariables();

    builder.Services.AddSerilog((services, lc) => lc
        .MinimumLevel.Information()
        .ReadFrom.Services(services)
        .WriteTo.Console()
        .WriteTo.File($"logs/{assemblyName}.log", rollingInterval: RollingInterval.Hour));

    builder.Services.AddControllers();

    // Add Domain feature services and DB Context
    builder.AddDomain();

    // Add Database & Supabase Health Checks
    builder.Services.AddDatabaseHealthChecks();

    builder.Services.AddOpenApi(options =>
    {
        options.AddDocumentTransformer((document, _, _) =>
        {
            document.Components ??= new OpenApiComponents();
            document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
            document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "JWT Authorization header using the Bearer scheme. Example: \"Bearer {token}\""
            };
            return Task.CompletedTask;
        });
    });

    // Add JWT Authentication (fail closed if secret key is missing or too short)
    var jwtSettings = builder.Configuration.GetSection("JwtSettings");
    var secretKey = jwtSettings["SecretKey"];
    if (string.IsNullOrWhiteSpace(secretKey) || secretKey.Length < 32)
    {
        throw new InvalidOperationException("JwtSettings:SecretKey must be configured and at least 32 characters long.");
    }

    builder.Services.AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtSettings["Issuer"],
            ValidAudience = jwtSettings["Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey)),
            ClockSkew = TimeSpan.Zero
        };
    });

    builder.Services.AddAuthorization();

    // Add CORS policy for Blazor WebApp
    string[] allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
        ?? ["https://localhost:7094", "http://localhost:5199"];

    builder.Services.AddCors(options =>
    {
        options.AddPolicy("AllowAll", policy =>
        {
            policy.WithOrigins(allowedOrigins)
                  .AllowAnyMethod()
                  .AllowAnyHeader()
                  .AllowCredentials();
        });
    });

    // Configure Rate Limiting
    // Behind a proxy every request has the proxy's address. Name a header here only if the host always overwrites it, or clients can fake it.
    var clientIpHeader = builder.Configuration["RateLimiting:ClientIpHeader"];
    builder.Services.AddRateLimiter(options =>
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.OnRejected = async (context, cancellationToken) =>
            await context.HttpContext.Response.WriteAsJsonAsync(Result.Failure("Too many requests. Please wait a minute and try again."), cancellationToken);

        AddPerClientPolicy("auth-policy", 20);
        AddPerClientPolicy("session-policy", 60);
        AddPerClientPolicy("magic-link-policy", 10);

        void AddPerClientPolicy(string name, int permitsPerMinute) => options.AddPolicy(name, context =>
            RateLimitPartition.GetFixedWindowLimiter(
                (string.IsNullOrEmpty(clientIpHeader) ? null : context.Request.Headers[clientIpHeader].FirstOrDefault())
                    ?? context.Connection.RemoteIpAddress?.ToString() ?? "anon",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permitsPerMinute,
                    Window = TimeSpan.FromMinutes(1)
                }));
    });

    var app = builder.Build();

    // Middleware pipeline (ExceptionHandler -> HSTS/HTTPS -> Routing -> CORS -> Auth -> Authz -> Endpoints)
    app.UseMiddleware<GlobalExceptionMiddleware>();
    app.UseMiddleware<SecurityHeadersMiddleware>();

    if (!app.Environment.IsDevelopment())
    {
        app.UseHttpsRedirection();
    }

    app.UseRouting();
    app.UseCors("AllowAll");

    if (app.Environment.IsDevelopment())
    {
        app.MapOpenApi();
        app.MapScalarApiReference(options =>
        {
            options.Authentication = new ScalarAuthenticationOptions
            {
                PreferredSecuritySchemes = ["Bearer"]
            };
        });
    }

    app.UseAuthentication();
    app.UseMiddleware<UserContextMiddleware>();
    app.UseAuthorization();
    app.UseRateLimiter();

    app.MapAppHealthChecks();
    app.MapControllers();

    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "[ACST.Api] Main => Application terminated unexpectedly");
    throw;
}
finally
{
    Log.CloseAndFlush();
}

internal static class StageConfigExtensions
{
    public static void AddStageConfig(this WebApplicationBuilder builder)
    {
        var dir = new DirectoryInfo(builder.Environment.ContentRootPath);
        string? configDir = null;

        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "Config");
            if (File.Exists(Path.Combine(candidate, "appsettings.json")))
            {
                configDir = candidate;
                break;
            }
            dir = dir.Parent;
        }

        if (configDir is null)
        {
            return;
        }

        var baseConfigPath = Path.Combine(configDir, "appsettings.json");
        builder.Configuration.AddJsonFile(baseConfigPath, optional: false, reloadOnChange: true);

        var stage = new ConfigurationBuilder()
            .AddJsonFile(baseConfigPath, optional: false)
            .Build()["Stage"];

        if (string.IsNullOrWhiteSpace(stage))
        {
            throw new InvalidOperationException("Stage must be configured in Config/appsettings.json.");
        }

        var stageConfigPath = Path.Combine(configDir, $"custom-settings-{stage}.json");
        builder.Configuration.AddJsonFile(stageConfigPath, optional: false, reloadOnChange: true);
    }
}
