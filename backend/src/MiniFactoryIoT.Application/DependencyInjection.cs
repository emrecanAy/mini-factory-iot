using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MiniFactoryIoT.Application.Telemetry;

namespace MiniFactoryIoT.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<TelemetryOptions>()
            .Bind(configuration.GetSection(TelemetryOptions.Section))
            .ValidateDataAnnotations()
            .Validate(o => o.WarningCelsius < o.CriticalCelsius, "WarningCelsius must be below CriticalCelsius.")
            .ValidateOnStart();

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<TelemetryValidator>();
        services.AddSingleton<TelemetryQueue>();
        services.AddScoped<ProcessTelemetry>();
        return services;
    }
}
