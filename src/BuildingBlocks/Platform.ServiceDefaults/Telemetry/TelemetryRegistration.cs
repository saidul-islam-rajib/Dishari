using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Platform.ServiceDefaults.Configuration;
using Platform.ServiceDefaults.Logging;
using Platform.ServiceDefaults.Versioning;

namespace Platform.ServiceDefaults.Telemetry;

internal static class TelemetryRegistration
{
    public static void AddTelemetry(this WebApplicationBuilder builder, ServiceVersion version)
    {
        var options = builder.Services.AddValidated<TelemetryOptions>(builder.Configuration, TelemetryOptions.Section);

        var telemetry = builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(version.Service, serviceVersion: version.Version)
                .AddAttributes([KeyValuePair.Create<string, object>("service.commit", version.Commit)]))
            .WithTracing(tracing => tracing
                .AddSource([.. options.Sources])
                .AddAspNetCoreInstrumentation(web => web.Filter = context => !Health.HealthEndpoints.IsHealthPath(context.Request.Path))
                .AddHttpClientInstrumentation())
            .WithMetrics(metrics => metrics
                .AddMeter([.. options.Meters])
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddRuntimeInstrumentation());

        if (options.Endpoint is not { } endpoint)
        {
            return;
        }

        builder.Logging.AddOpenTelemetry(logging =>
        {
            logging.IncludeFormattedMessage = true;
            logging.AddProcessor(services => new PrivateLogProcessor(services.GetRequiredService<PrivateText>()));
        });
        telemetry.UseOtlpExporter(OpenTelemetry.Exporter.OtlpExportProtocol.Grpc, endpoint);
    }
}
