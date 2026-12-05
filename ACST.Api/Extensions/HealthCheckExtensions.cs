using ACST.Database.ApplicationDbContextModels.Models;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace ACST.Api.Extensions;

public static class HealthCheckExtensions
{
    public static IServiceCollection AddDatabaseHealthChecks(this IServiceCollection services)
    {
        services.AddHealthChecks()
            .AddDbContextCheck<AppDbContext>(
                name: "supabase_db",
                failureStatus: HealthStatus.Unhealthy,
                tags: new[] { "db", "supabase", "postgres" });

        return services;
    }

    public static IEndpointConventionBuilder MapAppHealthChecks(this IEndpointRouteBuilder endpoints)
    {
        return endpoints.MapHealthChecks("/health");
    }
}
