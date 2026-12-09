using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MiniFactoryIoT.Application.Abstractions;
using MiniFactoryIoT.Infrastructure.Mqtt;
using MiniFactoryIoT.Infrastructure.Persistence;
using MiniFactoryIoT.Infrastructure.Processing;

namespace MiniFactoryIoT.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Postgres")
            ?? throw new InvalidOperationException("ConnectionStrings:Postgres is not set.");

        services.AddDbContext<FactoryDbContext>(options => options
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention());
        services.AddScoped<ITelemetryStore, TelemetryStore>();
        services.AddScoped<IFactoryQueries, FactoryQueries>();

        services.AddOptions<MqttOptions>()
            .Bind(configuration.GetSection(MqttOptions.Section))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // To add another protocol later, register one more ITelemetrySource here,
        // e.g. services.AddSingleton<ITelemetrySource, OpcUaTelemetrySource>().
        services.AddSingleton<ITelemetrySource, MqttTelemetrySource>();
        services.AddHostedService<TelemetrySourceHost>();
        services.AddHostedService<TelemetryProcessor>();

        services.AddHealthChecks()
            .AddCheck<DatabaseHealthCheck>("database")
            .AddCheck<TelemetrySourceHealthCheck>("telemetry-source");
        return services;
    }

    /// <summary>
    /// Applies pending migrations, waiting for PostgreSQL if it is still starting. Convenient for a
    /// learning project; a production deployment would run migrations as a separate step.
    /// </summary>
    public static async Task MigrateDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FactoryDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Database");
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await db.Database.MigrateAsync(cancellationToken);
                logger.LogInformation("Database is up to date");
                return;
            }
            catch (Exception ex) when (attempt < 10 && TelemetryProcessor.IsTransient(ex))
            {
                logger.LogWarning("PostgreSQL is not ready ({Error}); attempt {Attempt}/10", ex.Message, attempt);
                await Task.Delay(TimeSpan.FromSeconds(3), cancellationToken);
            }
        }
    }
}
