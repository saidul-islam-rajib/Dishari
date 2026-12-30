using System.Reflection;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;
using Platform.Application;
using Platform.ServiceDefaults.Configuration;
using Platform.ServiceDefaults.Health;
using Platform.ServiceDefaults.Http;
using Platform.ServiceDefaults.Logging;
using Platform.ServiceDefaults.Telemetry;
using Platform.ServiceDefaults.Versioning;

namespace Platform.ServiceDefaults;

public static class ServiceDefaultsRegistration
{
    public const string VersionPath = "/version";

    public static WebApplicationBuilder AddServiceDefaults(this WebApplicationBuilder builder, Assembly service)
    {
        ArgumentNullException.ThrowIfNull(builder);
        SharedConfiguration.AddFirst(builder.Configuration);
        var version = ServiceVersion.Read(service);

        builder.Services.TryAddSingleton(TimeProvider.System);
        builder.Services.AddSingleton(version);
        builder.Services.AddValidated<PrivacyOptions>(builder.Configuration, PrivacyOptions.Section);
        builder.Services.AddSingleton<PrivateText>();
        builder.Services.AddHealthChecks();
        builder.Services.AddHttpContextAccessor();
        builder.Services.TryAddScoped<ICurrentUser, RequestUser>();
        builder.Services.AddExceptionHandler<FailureHandler>();
        builder.Services.Configure<RouteHandlerOptions>(routes => routes.ThrowOnBadRequest = true);
        builder.Services.ConfigureHttpJsonOptions(json =>
        {
            json.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
            json.SerializerOptions.Converters.Add(new SafeTextConverter());
            json.SerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
        });

        builder.Logging.ClearProviders();
        builder.Logging.AddConsoleFormatter<PrivateJsonFormatter, ConsoleFormatterOptions>();
        builder.Logging.AddConsole(console => console.FormatterName = PrivateJsonFormatter.FormatterName);
        builder.AddTelemetry(version);
        return builder;
    }

    public static WebApplication UseServiceDefaults(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.UseExceptionHandler(_ => { });
        app.UseSafeQueries();
        app.MapHealth();
        app.MapGet(VersionPath, (ServiceVersion version) => version);
        return app;
    }
}
