using System.Net;
using System.Net.Mail;
using ACST.Database.ApplicationDbContextModels.Models;
using ACST.Domain.Features.Analytics;
using ACST.Domain.Features.Auth;
using ACST.Domain.Features.Auth.Otp;
using ACST.Domain.Features.ClassSessions;
using ACST.Domain.Features.GoogleCalendar;
using ACST.Domain.Features.Holidays;
using ACST.Domain.Features.Modules;
using ACST.Domain.Features.RecurringSchedules;
using ACST.Domain.Features.RolePermission;
using ACST.Domain.Features.Search;
using ACST.Domain.Features.Semesters;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ACST.Domain.Features
{
    public static class FeatureManager
    {
        public static void AddDomain(this WebApplicationBuilder builder)
        {
            // Database with transient fault resilience
            builder.Services.AddDbContextPool<AppDbContext>(options =>
                options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection"), npgsqlOptions =>
                {
                    npgsqlOptions.EnableRetryOnFailure(
                        maxRetryCount: 3,
                        maxRetryDelay: TimeSpan.FromSeconds(5),
                        errorCodesToAdd: null);
                }));

            // HttpContextAccessor for ClaimsPrincipal access
            builder.Services.AddHttpContextAccessor();

            // Feature Services
            var emailConfig = builder.Configuration.GetSection("Email");
            var fromAddress = emailConfig["FromAddress"] ?? "no-reply@chronon.local";
            var fromName = emailConfig["FromName"] ?? "Chronon";
            var smtpHost = emailConfig["Host"] ?? string.Empty;
            var smtpPort = emailConfig.GetValue<int>("Port", 587);
            var smtpUsername = emailConfig["Username"];
            var smtpPassword = emailConfig["Password"];
            var enableSsl = emailConfig.GetValue<bool>("EnableSsl", true);

            builder.Services
                .AddFluentEmail(fromAddress, fromName)
                .AddSmtpSender(() => new SmtpClient(smtpHost, smtpPort)
                {
                    EnableSsl = enableSsl,
                    Credentials = string.IsNullOrEmpty(smtpUsername)
                        ? null
                        : new NetworkCredential(smtpUsername, smtpPassword)
                });

            builder.Services.AddMediator(o => o.ServiceLifetime = ServiceLifetime.Scoped);
            builder.Services.AddScoped<OtpService>();

            builder.Services.AddScoped<ITokenService, TokenService>();
            builder.Services.AddScoped<IAuthService, AuthService>();
            builder.Services.AddScoped<IRolePermissionService, RolePermissionService>();
            builder.Services.AddScoped<IModuleService, ModuleService>();
            builder.Services.AddScoped<ISemesterService, SemesterService>();
            builder.Services.AddScoped<IRecurringScheduleService, RecurringScheduleService>();
            var googleConfig = builder.Configuration.GetSection("GoogleCalendar");
            var enabled = googleConfig.GetValue<bool>("Enabled", false);
            var hasCredentials = !string.IsNullOrEmpty(googleConfig["ClientId"]) && !string.IsNullOrEmpty(googleConfig["ClientSecret"]);

            if (enabled && hasCredentials)
            {
                builder.Services.AddScoped<IGoogleCalendarService, GoogleCalendarService>();
            }
            else
            {
                builder.Services.AddScoped<IGoogleCalendarService, DisabledGoogleCalendarService>();
            }
            builder.Services.AddScoped<IHolidayService, HolidayService>();
            builder.Services.AddScoped<IClassSessionService, ClassSessionService>();
            builder.Services.AddScoped<IAnalyticsService, AnalyticsService>();
            builder.Services.AddScoped<ISearchService, SearchService>();
        }
    }
}
